using System.Runtime.CompilerServices;

namespace System.Windows;

/// <summary>Event WPF yang di Avalonia bernama atau berbentuk lain. Ditulis seperti event biasa: <c>elemen.MouseEnter += …</c>.</summary>
public readonly struct Hook<T>(object owner, string name, Func<T, Action> attach) where T : Delegate
{
    private static readonly ConditionalWeakTable<object, Dictionary<(string, T), Action>> Known = [];

    public static Hook<T> operator +(Hook<T> hook, T handler) { hook.Add(handler); return hook; }
    public static Hook<T> operator -(Hook<T> hook, T handler) { hook.Remove(handler); return hook; }

    private void Add(T handler) => Known.GetValue(owner, _ => [])[(name, handler)] = attach(handler);
    private void Remove(T handler)
    {
        if (Known.TryGetValue(owner, out var list) && list.Remove((name, handler), out var detach)) detach();
    }
}
