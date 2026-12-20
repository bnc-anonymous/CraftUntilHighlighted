using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using ExileCore2;
using ExileCore2.PoEMemory;
using ExileCore2.PoEMemory.Models;

namespace CraftUntilHighlighted;

/// <summary>
/// Which currency is right-clicked for use, and whether it is on the Allowed currencies list.
///
/// The selection is ExileCore2's Cursor.BaseItemType, taken only when it names a currency (metadata under
/// Metadata/Items/Currency/). A selection that cannot be named is never allowed. Nothing else names it: a right-clicked
/// stack stays where it is and the Cursor1 inventory stays empty, and IngameUi.Cursor.ActionString and ActionSound are per
/// kind of action, the same "reroll" for Chaos, Greater Chaos and Perfect Chaos Orbs (dumps 2026-10-26, 2026-10-27 and
/// 2026-12-20). On the 1.0 client Cursor.BaseItemType named a Chaos Orb and a Greater Chaos Orb apart (dumps 2026-12-20
/// 00:14:28 and 00:14:32), the same base item types the cursor element's own BaseItemTypes row named.
///
/// **Asked for by name, because this plugin compiles against ExileCore2 261201, which has no Cursor.BaseItemType.** The
/// property came with a later build (261211 has it). On a HUD without it nothing reads as selected, the craft square never
/// appears, and the log says so once. Until 2026-12-20 the selection was read raw off the cursor element instead - a
/// base item type hash at +0x484 on the old client, a pointer to the BaseItemTypes.dat row at +0x3E8 on the 1.0 client -
/// because ExileCore2 260907 and 261201 exposed nothing that named it.
/// </summary>
internal static class SelectedCurrency
{
    private const string CurrencyPath = "Metadata/Items/Currency/";

    /// <summary>
    /// How long one Allowed currencies pattern may take to match before it counts as no match. Chosen: far longer than a
    /// name or a metadata path takes, short enough that a pattern that backtracks badly cannot stall a frame.
    /// </summary>
    private static readonly TimeSpan PatternTimeout = TimeSpan.FromMilliseconds(20);

    /// <summary>Each Allowed currencies line as a compiled pattern, or null where it is not a valid regular expression.</summary>
    private static readonly Dictionary<string, Regex> PatternOfLine = new(StringComparer.Ordinal);

    /// <summary>The base item type of the currency right-clicked for use, or null when none is selected or it cannot be named.</summary>
    public static BaseItemType BaseItemTypeIfSelected(GameController gc)
    {
        var cursor = Safe.Read(gc, static g => g.IngameState.IngameUi.Cursor, null);

        if (string.IsNullOrEmpty(Safe.Read(cursor, static c => c?.ActionString, "")))
            return null;

        return CursorBaseItemType(cursor) is { } itemType &&
               Safe.Read(itemType, static t => t.Metadata, "").StartsWith(CurrencyPath, StringComparison.Ordinal)
            ? itemType
            : null;
    }

    /// <summary>Whether a currency is right-clicked for use and it is on the Allowed currencies list.</summary>
    public static bool AllowedIsSelected(GameController gc, CraftUntilHighlightedSettings settings) =>
        IsAllowed(BaseItemTypeIfSelected(gc), settings);

    /// <summary>
    /// Whether a base item type is on the Allowed currencies list: some line, as a regular expression ignoring case, matches
    /// the whole of its base name or the whole of its metadata path. Whole, so "Chaos Orb" does not also allow the Perfect
    /// Chaos Orb; ".* Catalyst" allows every catalyst. A line that is not a valid regular expression matches nothing.
    /// </summary>
    public static bool IsAllowed(BaseItemType itemType, CraftUntilHighlightedSettings settings)
    {
        var name = Safe.Read(itemType, static t => t?.BaseName, null);
        var metadata = Safe.Read(itemType, static t => t?.Metadata, null);

        if (string.IsNullOrEmpty(name) && string.IsNullOrEmpty(metadata))
            return false;

        foreach (var line in settings.AllowedCurrencies.Content)
        {
            if (PatternOf(line?.Value) is not { } pattern)
                continue;

            if (WholeMatch(pattern, name) || WholeMatch(pattern, metadata))
                return true;
        }

        return false;
    }

    /// <summary>
    /// ExileCore2's Cursor.BaseItemType for this cursor, or null: none on the cursor, or a HUD whose ExileCore2 has no such
    /// property. See the class summary for why it is asked for by name.
    /// </summary>
    public static BaseItemType CursorBaseItemType(Element cursor)
    {
        if (cursor == null || CursorBaseItemTypeProperty(cursor) is not { } property)
            return null;

        return Safe.Read(() => property.GetValue(cursor) as BaseItemType, null);
    }

    /// <summary>
    /// Whether the HUD's ExileCore2 has Cursor.BaseItemType, for the dump. Null until a cursor has been looked at.
    /// </summary>
    public static bool? HasCursorBaseItemType { get; private set; }

    /// <summary>
    /// The Cursor.BaseItemType property of the cursor's type, looked up once and kept; null, logged once, when this
    /// ExileCore2 has none or it is not a BaseItemType.
    /// </summary>
    private static PropertyInfo CursorBaseItemTypeProperty(Element cursor)
    {
        if (HasCursorBaseItemType == null)
        {
            var property = cursor.GetType().GetProperty("BaseItemType", BindingFlags.Public | BindingFlags.Instance);

            _cursorBaseItemTypeProperty = property != null && typeof(BaseItemType).IsAssignableFrom(property.PropertyType)
                ? property
                : null;
            HasCursorBaseItemType = _cursorBaseItemTypeProperty != null;

            if (_cursorBaseItemTypeProperty == null)
                DebugWindow.LogMsg("[CraftUntilHighlighted] This HUD's ExileCore2 has no Cursor.BaseItemType, so the " +
                                   "selected currency cannot be named and the craft square will not appear. Update the HUD.", 30f);
        }

        return _cursorBaseItemTypeProperty;
    }

    private static PropertyInfo _cursorBaseItemTypeProperty;

    /// <summary>A line's pattern, anchored to match whole, compiled once and kept; null for a blank or invalid line.</summary>
    private static Regex PatternOf(string line)
    {
        var text = line?.Trim();

        if (string.IsNullOrEmpty(text))
            return null;

        if (PatternOfLine.TryGetValue(text, out var known))
            return known;

        Regex pattern;

        try
        {
            pattern = new Regex($"^(?:{text})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, PatternTimeout);
        }
        catch (ArgumentException)
        {
            pattern = null;
        }

        PatternOfLine[text] = pattern;
        return pattern;
    }

    private static bool WholeMatch(Regex pattern, string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        try
        {
            return pattern.IsMatch(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
