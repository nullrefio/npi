// The API's Program/Startup boot a Serilog ReloadableLogger bound to the process-wide static Log.Logger.
// CustomWebApplicationFactory boots one full host per IT test class, so parallel collections race on that
// shared instance. Serialize the controller integration tests.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
