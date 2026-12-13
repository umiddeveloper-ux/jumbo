namespace Jumbo.Shared.Entities;

// A Telegram chat that follows pupils without having an account on the site: a curator of a team or a parent.
// (A teacher, a director and a pupil connect through a link of the site and live in TelegramConnection.)
public class TelegramFollower
{
    public int TelegramFollowerId { get; set; }

    // The private chat of the person. For a curator it is also his Telegram id: the team lists it (SchoolClass.CuratorTelegramId).
    public long ChatId { get; set; }

    // "curator" | "parent"
    public string Kind { get; set; } = FollowerKinds.Parent;

    // Parent only: the key of the phone number the parent confirmed with the contact button (see PhoneKey); the children are the
    // learners whose phone has the same key.
    public string? Phone { get; set; }

    public string? TelegramName { get; set; }

    // Language of the messages to this chat: ru | uz | en | uzn.
    public string Lang { get; set; } = "ru";

    // What has been reported to a parent already: the newest exam and the newest award of the children (a parent gets each once).
    public DateTime? LastExamAt { get; set; }
    public DateTime? LastAwardAt { get; set; }

    public bool NotifyOff { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class FollowerKinds
{
    public const string Curator = "curator";
    public const string Parent = "parent";
}
