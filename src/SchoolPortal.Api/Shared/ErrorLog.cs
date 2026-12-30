namespace SchoolPortal.Api.Shared;

/// <summary>
/// Writes warnings and errors to App_Data/errors.log, a short block for each, so they are easy to read. In
/// development only: a live server needs a log service. The file can name people, and git ignores it.
/// </summary>
public sealed class ErrorLog(string path) : ILoggerProvider, ISupportExternalScope
{
    private const long MaxBytes = 5 * 1024 * 1024;
    private readonly Lock gate = new();
    private IExternalScopeProvider? scopes;

    public static void AddTo(WebApplicationBuilder builder)
    {
        var folder = Directory.CreateDirectory(Path.Combine(builder.Environment.ContentRootPath, "App_Data"));
        builder.Logging.AddProvider(new ErrorLog(Path.Combine(folder.FullName, "errors.log")));
    }

    public ILogger CreateLogger(string category) => new Writer(this);
    public void SetScopeProvider(IExternalScopeProvider provider) => scopes = provider;
    public void Dispose() { }

    private void Write(LogLevel level, string message, Exception? error)
    {
        var request = "";
        scopes?.ForEachScope((scope, _) =>
        {
            if (scope is IEnumerable<KeyValuePair<string, object?>> values)
                foreach (var (key, value) in values)
                    if (key == "RequestPath")
                        request = $" {value}";
        }, 0);
        var text = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level}{request}{Environment.NewLine}  {message}{Environment.NewLine}";
        for (var cause = error; cause is not null; cause = cause.InnerException)
            text += $"  {cause.GetType().Name}: {cause.Message}{Environment.NewLine}";

        lock (gate)
            try
            {
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    File.Move(path, $"{path}.old", overwrite: true);
                File.AppendAllText(path, text + Environment.NewLine);
            }
            catch (IOException)
            {
                // The console still has it. A full disk must not stop a request.
            }
    }

    private sealed class Writer(ErrorLog log) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => level is >= LogLevel.Warning and < LogLevel.None;

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error,
            Func<TState, Exception?, string> format)
        {
            if (IsEnabled(level))
                log.Write(level, format(state, error), error);
        }
    }
}
