using DAOlicious.Domain;

namespace DAOlicious.Web.Diary;

/// <summary>How a logged recipe shows in the diary: its photo and its verdict for the diary's person.</summary>
/// <param name="Image">The photo's address, or null without one.</param>
/// <param name="Verdict">The traffic light for the person.</param>
/// <param name="Uncertain">Yellow only because of lines no list knows ("Ungeprüft", ADR 0074).</param>
public sealed record DiaryRecipeLook(string? Image, Verdict Verdict, bool Uncertain);
