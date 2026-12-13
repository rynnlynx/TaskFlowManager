namespace TaskFlowManager.Models;

public static class AppRoles
{
    public const string Owner = "Owner";
    public const string CoOwner = "CoOwner";
    public const string Manager = "Manager";
    public const string Supervisor = "Supervisor";
    public const string Employee = "Employee";

    // Highest rank first
    public static readonly string[] All = { Owner, CoOwner, Manager, Supervisor, Employee };

    // For [Authorize(Roles = ...)] attributes
    public const string TeamAccess = Owner + "," + CoOwner + "," + Manager + "," + Supervisor;
    public const string RoleAdmins = Owner + "," + CoOwner;

    public static int Rank(string role) => role switch
    {
        Owner => 5,
        CoOwner => 4,
        Manager => 3,
        Supervisor => 2,
        _ => 1
    };

    public static string Display(string role) => role == CoOwner ? "Co-Owner" : role;

    // Owner and Co-Owner don't clock in. Manager, Supervisor, and Employee do.
    public static bool CanClock(string role) => Rank(role) <= Rank(Manager);

    // Supervisor and above can post updates
    public static bool CanPost(string role) => Rank(role) >= Rank(Supervisor);

    public static string AudienceLabel(int rank) => rank switch
    {
        >= 4 => "Everyone except the Owner",
        3 => "Managers, Supervisors, and Employees",
        2 => "Supervisors and Employees",
        _ => "Employees only"
    };
}