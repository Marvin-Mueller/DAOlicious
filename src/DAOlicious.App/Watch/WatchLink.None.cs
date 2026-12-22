#if !IOS
namespace DAOlicious.App.Watch;

/// <content>Mac and Android have no Apple Watch to talk to.</content>
public sealed partial class WatchLink
{
    /// <inheritdoc cref="IsSupported" />
    public static partial bool IsSupported => false;

    private static partial bool Send(string state) => false;
}
#endif
