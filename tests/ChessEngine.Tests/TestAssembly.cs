using Xunit;

// The in-process engine keeps search state in static fields (transposition
// table, killers, history, and per-search counters), so tests that search must
// not run concurrently.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
