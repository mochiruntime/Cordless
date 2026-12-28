namespace Cordless.Configuration;

public sealed record AppSettings
{
    public const int MinDebounceMs = 50;
    public const int MaxDebounceMs = 2000;
    public const int DefaultDebounceMs = 200;

    public bool Enabled { get; init; } = true;

    public bool SyncPlayback { get; init; } = true;

    public bool SyncRecording { get; init; } = true;

    public int DebounceMs { get; init; } = DefaultDebounceMs;

    public AppSettings Normalized() => this with
    {
        DebounceMs = Math.Clamp(DebounceMs, MinDebounceMs, MaxDebounceMs),
    };
}
