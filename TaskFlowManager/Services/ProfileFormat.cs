namespace TaskFlowManager.Services;

public static class ProfileFormat
{
    public static int? Age(DateTime? birthday, DateTime today)
    {
        if (birthday == null) return null;
        var b = birthday.Value.Date;
        int age = today.Year - b.Year;
        if (b > today.AddYears(-age)) age--;
        return age < 0 ? null : age;
    }

    public static string Tenure(DateTime joined, DateTime today)
    {
        var start = joined.Date;
        if (start >= today) return "Joined today";

        int months = (today.Year - start.Year) * 12 + today.Month - start.Month;
        if (today.Day < start.Day) months--;

        if (months >= 12)
        {
            int y = months / 12, m = months % 12;
            return $"{y} year{(y == 1 ? "" : "s")}" + (m > 0 ? $", {m} month{(m == 1 ? "" : "s")}" : "");
        }
        if (months >= 1) return $"{months} month{(months == 1 ? "" : "s")}";

        int days = (today - start).Days;
        return $"{days} day{(days == 1 ? "" : "s")}";
    }
}