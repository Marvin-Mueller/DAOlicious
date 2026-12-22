namespace DAOlicious.Web.Diary;

/// <summary>How a day went as far as the diary knows: nothing said yet, without complaints, or with complaints.</summary>
public enum DiaryMood
{
    /// <summary>No answer for the day yet.</summary>
    Unknown = 0,

    /// <summary>"Ohne Beschwerden" was logged for the day.</summary>
    Good = 1,

    /// <summary>At least one complaint was logged for the day.</summary>
    Complaints = 2,
}
