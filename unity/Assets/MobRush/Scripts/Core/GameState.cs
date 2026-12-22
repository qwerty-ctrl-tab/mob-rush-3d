namespace MobRush
{
    /// <summary>High-level run states. Phase 1 flow: WaitingForInput -> Running -> Finished/Defeated.
    /// There is deliberately NO countdown state: first pointer input starts the run instantly.</summary>
    public enum GameState
    {
        WaitingForInput,
        Running,
        Finished,
        Defeated
    }
}
