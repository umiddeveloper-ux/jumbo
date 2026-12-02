using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Jumbo.Api.Services.Click;

/// <summary>What Click sent to Prepare or Complete, already parsed (the signature is checked by the controller before this is built).</summary>
public record ClickCall(long ClickTransId, long ClickPaydocId, long OrderId, decimal Amount, long? PrepareId, int Error);

/// <summary>
/// The Click Shop API (an order per paid version, like Payme). <see cref="PrepareAsync"/> reserves the order and answers with our id of the payment;
/// <see cref="CompleteAsync"/> switches the version on when Click confirms that the money was taken (or cancels the payment when Click says it
/// failed). Money paths run in a database transaction, under the same lock of the order that Payme uses, so a repeated or parallel call can never
/// switch a version on twice; the unique indexes are the last guard. Each method returns the id Click wants back or throws a <see cref="ClickException"/>.
/// </summary>
public class ClickService(AppDbContext db, TimeProvider clock)
{
    /// <summary>A prepared payment that was not completed within this time may be replaced by a new one for the same order.</summary>
    public static readonly TimeSpan PrepareHold = TimeSpan.FromMinutes(30);

    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;

    /// <summary>Returns merchant_prepare_id.</summary>
    public async Task<long> PrepareAsync(ClickCall call)
    {
        try
        {
            return await PrepareCoreAsync(call);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // two calls met: the loser of the unique index re-reads what the winner wrote
            db.ChangeTracker.Clear();
            var t = await db.ClickTransactions.AsNoTracking().SingleOrDefaultAsync(x => x.ClickTransId == call.ClickTransId);
            if (t is { State: ClickStates.Prepared }) return t.ClickTransactionId;
            throw ClickException.BadRequest("the order is being paid");
        }
    }

    private async Task<long> PrepareCoreAsync(ClickCall call)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await LockAsync(call.OrderId);

        // a repeated Prepare of the same payment gets the same answer
        var existing = await db.ClickTransactions.SingleOrDefaultAsync(t => t.ClickTransId == call.ClickTransId);
        if (existing is not null)
        {
            if (existing.PaymentOrderId != call.OrderId) throw ClickException.BadRequest();
            return existing.State switch
            {
                ClickStates.Prepared => existing.ClickTransactionId,
                ClickStates.Completed => throw ClickException.AlreadyPaid(),
                _ => throw ClickException.Cancelled(),
            };
        }

        var order = await db.PaymentOrders.SingleOrDefaultAsync(o => o.PaymentOrderId == call.OrderId) ?? throw ClickException.OrderNotFound();
        if (call.Amount != order.AmountSum) throw ClickException.WrongAmount();
        if (order.Status == PaymentOrderStatus.Paid) throw ClickException.AlreadyPaid();
        if (order.Status == PaymentOrderStatus.Cancelled) throw ClickException.Cancelled();

        // another payment of the order: a completed one means it is paid; a young prepared one is still being paid; an old one is let go
        var now = NowUtc;
        var live = await db.ClickTransactions.Where(t => t.PaymentOrderId == order.PaymentOrderId && (t.State == ClickStates.Prepared || t.State == ClickStates.Completed)).ToListAsync();
        foreach (var other in live)
        {
            if (other.State == ClickStates.Completed) throw ClickException.AlreadyPaid();
            if (other.CreatedAt > now - PrepareHold) throw ClickException.BadRequest("the order is being paid");
            other.State = ClickStates.Cancelled;
            other.CancelledAt = now;
        }
        if (live.Count > 0) await db.SaveChangesAsync();      // the old one is out of the unique index before the new one goes in

        // a payment through Payme is on its way or done
        if (await db.PaymeTransactions.AnyAsync(t => t.PaymentOrderId == order.PaymentOrderId && (t.State == PaymeStates.Created || t.State == PaymeStates.Completed)))
            throw ClickException.BadRequest("the order is being paid");

        // the version must still be possible to buy (a higher one may have been bought meanwhile) and the learner must still be there
        if (order.UserId is not { } userId) throw ClickException.CannotUpdate();
        var user = await db.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => new { u.Plan, u.PlanUntil }).SingleOrDefaultAsync();
        if (user is null || Plans.Rank(Plans.Effective(user.Plan, user.PlanUntil, now)) > Plans.Rank(order.Plan)) throw ClickException.CannotUpdate();

        var row = new ClickTransaction
        {
            ClickTransId = call.ClickTransId, ClickPaydocId = call.ClickPaydocId, PaymentOrderId = order.PaymentOrderId,
            AmountSum = order.AmountSum, State = ClickStates.Prepared, CreatedAt = now,
        };
        db.ClickTransactions.Add(row);
        order.Status = PaymentOrderStatus.Waiting;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return row.ClickTransactionId;
    }

    /// <summary>Returns merchant_confirm_id.</summary>
    public async Task<long> CompleteAsync(ClickCall call)
    {
        var prepareId = call.PrepareId ?? throw ClickException.TransactionNotFound();
        var orderId = await db.ClickTransactions.AsNoTracking().Where(t => t.ClickTransactionId == prepareId)
            .Select(t => (long?)t.PaymentOrderId).SingleOrDefaultAsync() ?? throw ClickException.TransactionNotFound();

        await using var tx = await db.Database.BeginTransactionAsync();
        await LockAsync(orderId);

        var t = await db.ClickTransactions.SingleOrDefaultAsync(x => x.ClickTransactionId == prepareId) ?? throw ClickException.TransactionNotFound();
        if (t.ClickTransId != call.ClickTransId) throw ClickException.TransactionNotFound();
        if (t.PaymentOrderId != call.OrderId) throw ClickException.OrderNotFound();
        if (call.Amount != t.AmountSum) throw ClickException.WrongAmount();

        if (t.State == ClickStates.Completed) throw ClickException.AlreadyPaid();          // a repeat of Complete
        if (t.State == ClickStates.Cancelled) throw ClickException.Cancelled();

        var order = await db.PaymentOrders.SingleAsync(o => o.PaymentOrderId == orderId);
        var now = NowUtc;

        // Click says the payment failed on its side: the order may be paid again
        if (call.Error < 0)
        {
            Cancel(t, order, call.Error, now);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            throw ClickException.Cancelled();
        }

        // the learner deleted the account, or a higher version is in force now: there is nothing to give, Click returns the money
        if (order.UserId is not { } userId)
        {
            await CancelAndCommitAsync(t, order, -7, now, tx);
            throw ClickException.CannotUpdate();
        }
        await LockUserAsync(userId);
        var user = await db.Users.SingleAsync(u => u.UserId == userId);
        if (!PaymentOrderActions.TryActivate(user, order, now))
        {
            await CancelAndCommitAsync(t, order, -7, now, tx);
            throw ClickException.CannotUpdate();
        }

        t.State = ClickStates.Completed;
        t.CompletedAt = now;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return t.ClickTransactionId;
    }

    private async Task CancelAndCommitAsync(ClickTransaction t, PaymentOrder order, int error, DateTime now, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx)
    {
        Cancel(t, order, error, now);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static void Cancel(ClickTransaction t, PaymentOrder order, int error, DateTime now)
    {
        t.State = ClickStates.Cancelled;
        t.ClickError = error;
        t.CancelledAt = now;
        if (order.Status == PaymentOrderStatus.Waiting) order.Status = PaymentOrderStatus.New;
    }

    // The same locks as Payme: one per order, one per learner, held to the end of the transaction; always the order first.
    private Task LockAsync(long orderId) => db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({orderId})");
    private Task LockUserAsync(int userId) => db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({-(long)userId})");
}
