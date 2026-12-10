namespace Jumbo.Shared.Entities;

// One account, one role. Everybody starts as a Learner; staff roles are never self-assigned:
// they are granted by an Admin after a staff request is approved. A SalesManager is made by the Admin directly (admin page "Managers").
// New roles are only ever appended: the numbers are stored in the database.
public enum UserRole
{
    Learner = 0,
    Teacher = 1,
    Director = 2,
    Admin = 3,
    SalesManager = 4
}
