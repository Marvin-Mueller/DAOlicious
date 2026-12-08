using DAOlicious.Web.Guests;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Planning;

/// <summary>Display texts of occasions (wish 33b).</summary>
public static class PlanOccasionText
{
    /// <summary>Name of a course ("Vorspeise", "Hauptgang", "Dessert").</summary>
    public static string Course(MenuCourse course, Texts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return course switch
        {
            MenuCourse.Starter => t["Plan.Course.Starter"],
            MenuCourse.Main => t["Plan.Course.Main"],
            MenuCourse.Dessert => t["Plan.Course.Dessert"],
            _ => t["Plan.Course.Main"],
        };
    }
}
