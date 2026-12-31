namespace DAOlicious.Web.Import;

/// <summary>The device a background import reports back to: its reminder subscription and the app's origin.</summary>
public sealed record PushTarget(string SubscriptionId, string Origin);
