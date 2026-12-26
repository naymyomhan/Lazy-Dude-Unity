namespace LazyDude.Animation
{
    // What the Gameplay Debugger shows about the montages.
    public partial class MontagePlayer : IDebugInfo
    {
        string IDebugInfo.DebugTitle => "Montages";
        int IDebugInfo.DebugOrder => 10;

        void IDebugInfo.Describe(DebugPage page)
        {
            if (playbacks.Count == 0) page.Row("Playing", "nothing", DebugPage.Quiet);
            foreach (var playback in playbacks)
            {
                bool leaving = playback.IsBlendingOut;
                page.Bar($"{playback.Montage.name} > {playback.Section.name}", playback.Time - playback.Section.start, playback.Section.Length, leaving ? DebugPage.Quiet : DebugPage.Good);
                page.Row("└ share of the pose", $"{playback.weight:0%}{(leaving ? ", blending out" : "")}", DebugPage.Quiet);
                foreach (var window in playback.openWindows) page.Row("└ window", window.notify.Label ?? window.notify.GetType().Name, DebugPage.Warn);
            }
        }
    }
}
