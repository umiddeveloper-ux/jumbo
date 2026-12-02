# Click payment of a paid version (Shop API, an order per version, next to Payme)

State: **built and tested locally, NOT on the server, NOT switched on.** Without the settings below the Shop API answers `-1` (sign check failed) to
everybody and the site hides the Click button, so deploying the code does not start any payment. It needs one new table (`click_transactions`,
migration `AddClick`, applied by the API at start like the others).

## How it works

1. `/plans`: the learner picks Silver or Gold, a month or a year, and presses **Pay by card via Click** (next to the Payme button).
2. `POST api/payments/orders` with `provider: "click"` makes the same **order** as for Payme (`payment_orders`, price from `plan_prices`, never from
   the client) and returns the pay link:
   `https://my.click.uz/services/pay?service_id=..&merchant_id=..&amount=50000.00&transaction_param={order}&return_url=https://jumbo.uz/plans/paid/{order}`.
3. Click calls our **Shop API** `POST https://jumbo.uz/api/click` (form-urlencoded, signed with md5 and the secret key):
   - **Prepare** (`action=0`): checks the signature, the order and the amount, reserves the order, answers `merchant_prepare_id`;
   - **Complete** (`action=1`): the money is taken - the version is switched on (one database transaction, under the same lock of the order that
     Payme uses); if Click says the payment failed (`error < 0`) the payment is cancelled and the order can be paid again.
4. The learner returns to `/plans/paid/{order}`; the page asks the order every 3 seconds (about a minute) until it is paid.

Rules worth knowing: an order has at most one live payment across **both** providers (a unique index for Click, a check against Payme and back);
a repeated Prepare / Complete of Click gets the same answer / `-4 already paid` and never lengthens the version twice; a prepared payment that
Click never completed is replaced by a new one after 30 minutes; a higher version in force, or a deleted account, makes Complete answer `-7`
(Click then returns the money); an unknown or tampered call gets `-1`.

Errors answered (HTTP 200, JSON `error` / `error_note`): `-1` signature or switched off, `-2` wrong amount, `-3` wrong action, `-4` already paid,
`-5` order not found, `-6` transaction not found, `-7` cannot update, `-8` bad request / order being paid, `-9` cancelled.

**Not built:** a refund started on our side (Merchant API reversal `DELETE .../payment/reversal/:service_id/:payment_id`). A refund is made in the
Click cabinet by hand; the learner's period then has to be taken back by hand too (Click does not call us when it reverses). Ask if you want it.

## What to tell Click (merchant.click.uz -> "Services" -> the pencil of the service)

| | |
|---|---|
| Prepare URL | `https://jumbo.uz/api/click` |
| Complete URL | `https://jumbo.uz/api/click` (the same: the `action` field tells the call; `/api/click/prepare` and `/api/click/complete` exist too) |
| Method of starting the payment | a button / link on the site (the pay link above) |
| Fiscalization | not needed with one product code (IKPU) |
| Whitelist of the server (if Click asks, the server is outside TAS-IX) | IP `46.8.195.183`, domain `jumbo.uz`, port `443` |

Click then gives: **service id**, **merchant id**, **merchant user id**, **secret key**.

## Settings (environment variables of the `api` container; NEVER in the repository)

Run `.\tools\set-click.ps1` yourself: it asks the four values (the key hidden), writes them to the server `.env`, adds the lines below to
`docker-compose.prod.yml` once, recreates the `api` container and checks that a wrong signature answers `-1` and a right one `-5`.

| variable | what |
|---|---|
| `Click__ServiceId` | `service_id` of the service |
| `Click__MerchantId` | `merchant_id`; goes in the pay link |
| `Click__MerchantUserId` | `merchant_user_id` (for the Merchant API; not used yet) |
| `Click__SecretKey` | the secret key: every call of Click is signed with it |
| `Click__PayUrl` | the pay page (default `https://my.click.uz/services/pay`) |
| `Click__ReturnBaseUrl` | the site the learner returns to (default `https://jumbo.uz`) |

```yaml
      Click__ServiceId: "${CLICK_SERVICE_ID:-}"
      Click__MerchantId: "${CLICK_MERCHANT_ID:-}"
      Click__MerchantUserId: "${CLICK_MERCHANT_USER_ID:-}"
      Click__SecretKey: "${CLICK_SECRET_KEY:-}"
```

## Order of going live

1. Deploy the API and the site (the button stays hidden, the Shop API answers `-1`).
2. Register the URLs in merchant.click.uz and tell Click the answer to "which way to start the payment" (the button/link of the site).
3. Run `.\tools\set-click.ps1`; the second check must say `-5`.
4. Make a test payment with a real card for the smallest price (or ask Click for their test card), check the version is on and the order is `paid`
   (admin -> balance shows `Click 2`), and that the money arrives in the Click cabinet.
