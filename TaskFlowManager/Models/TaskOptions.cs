namespace TaskFlowManager.Models;

public static class TaskOptions
{
    public const string ToDo = "To Do";
    public const string InProgress = "In Progress";
    public const string Done = "Done";

    public static readonly string[] Statuses = { ToDo, InProgress, Done };
    public static readonly string[] Priorities = { "High", "Medium", "Low" };
}