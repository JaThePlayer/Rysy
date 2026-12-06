using System.Text.Json.Serialization;

namespace Rysy.Helpers;

/// <summary>
/// A token wrapping over a function that gets called when the cache gets invalidated.
/// </summary>
public sealed class CacheToken {
    public ulong Version { get; private set; }
    
    public bool Valid { get; private set; } = true;

    /// <summary>
    /// Called when the <see cref="Invalidate"/> method gets called and <see cref="Valid"/> is true.
    /// </summary>
    [JsonIgnore]
    public Action? OnInvalidate;

    /// <summary>
    /// Called when the <see cref="Invalidate"/> method gets called and <see cref="Valid"/> is true.
    /// After this gets called, this field gets set to null.
    /// </summary>
    [JsonIgnore]
    public Action? OnNextInvalidate;

    /// <summary>
    /// Called when this token gets disposed of or GC'd
    /// </summary>
    [JsonIgnore]
    public Action? OnDispose;

    public CacheToken() { }

    public CacheToken(Action onInvalidate) {
        OnInvalidate = onInvalidate;
    }

    public void Invalidate() {
        if (Valid) {
            Valid = false;
            Version++;
            OnInvalidate?.Invoke();
            if (OnNextInvalidate is { } onNext) {
                OnNextInvalidate = null;
                onNext();
            }
        }
    }

    public void InvalidateThenReset() {
        Invalidate();
        Reset();
    }

    /// <summary>
    /// Resets the token, setting <see cref="Valid"/> to true.
    /// </summary>
    public void Reset() => Valid = true;

    public Cache<T> CreateCache<T>(Func<T> generator) where T : class? {
        return new(this, generator);
    }

    public static CacheToken Combine(CacheToken a, CacheToken b) {
        CacheToken combined = new();
        // todo: ensure this works in all contexts
        a.OnInvalidate += () => combined.Invalidate();
        b.OnInvalidate += () => combined.Invalidate();
        a.OnDispose += () => combined = null!;
        b.OnDispose += () => combined = null!;
        
        return combined;
    }

    ~CacheToken() {
        OnDispose?.Invoke();
    }
}
