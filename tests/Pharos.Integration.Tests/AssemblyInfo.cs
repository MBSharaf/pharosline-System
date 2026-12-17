using Xunit;

// Each integration test spins up its own WebApplicationFactory with Hangfire InMemoryStorage
// (which internally binds Hangfire's static GlobalConfiguration/JobStorage.Current).
// Serializing integration test classes eliminates cross-factory static disposal races cleanly.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
