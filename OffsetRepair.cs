using System;
using ExileCore2;

namespace CraftUntilHighlighted;

/// <summary>
/// The offsets in Offsets as this session uses them, and the search that finds one again after a patch has moved it, so
/// the plugin keeps working until Offsets is updated.
///
/// A moved offset reads some other value, which is very unlikely to be the address of a currency's BaseItemTypes row. So
/// when a currency is selected and CursorSelectedBaseItemTypeRowOffset names none, the cursor element is searched for
/// 8-byte values that are the row of a currency, once per kind of selection. If they all name one currency, the first
/// offset it was found at becomes CursorSelectedBaseItemTypeRowOffset for the rest of the session, and the move is logged
/// once. If they name two, or none, nothing changes, the selection goes unnamed, and the craft square does not appear.
/// The dump's Cursor section shows the offset in use, what it named, and what the last search did.
/// </summary>
internal static class OffsetRepair
{
    /// <summary>
    /// How much of the cursor element is searched. Chosen, not measured: the same window as the dump's RawCursorProbe,
    /// which covers the row's offset on the 1.0 client (0x3E8) and the old client's hash (0x484). How large the cursor
    /// element is ExileCore2 does not say; a window past its end reads other memory, where a second currency's row would
    /// make the search refuse rather than guess.
    /// </summary>
    private const int SearchBytes = 0x600;

    /// <summary>
    /// The cursor's action string and action sound when the last search ran, so a kind of selection is searched once, not
    /// on every read. Not Cursor.Action: on the old client it was the selected stack's ItemVersion and so changed with each
    /// selection, but on the 1.0 client it reads UseItem for every currency (dumps 2026-12-20 00:01:40 and 00:01:54), which
    /// would have allowed one search per session.
    /// </summary>
    private static string _searchedForSelection;

    /// <summary>
    /// Where the selected stack's BaseItemTypes row is read: Offsets.CursorSelectedBaseItemTypeRow, or where the last search
    /// found it this session.
    /// </summary>
    public static int CursorSelectedBaseItemTypeRowOffset { get; private set; } = Offsets.CursorSelectedBaseItemTypeRow;

    /// <summary>What the last search did, for the dump. Empty until one has run.</summary>
    public static string LastSearch { get; private set; } = "";

    /// <summary>
    /// Searches the cursor element, 8 bytes at a time, for the selected stack's BaseItemTypes row, after
    /// CursorSelectedBaseItemTypeRowOffset read none. When every value found names the same currency, moves
    /// CursorSelectedBaseItemTypeRowOffset to the first and returns its row; otherwise, or when this kind of selection was
    /// searched already, returns 0. Up to SearchBytes / 8 dictionary lookups. currencyMetadataOfRow returns the metadata of
    /// the currency a row address names, or null for anything else.
    /// </summary>
    public static long FindCursorSelectedBaseItemTypeRow(GameController gc, Func<long, string> currencyMetadataOfRow)
    {
        var selection = Safe.Read(gc, static g => g.IngameState.IngameUi.Cursor.ActionString, "") + "|" +
                        Safe.Read(gc, static g => g.IngameState.IngameUi.Cursor.ActionSound, "");

        if (selection == _searchedForSelection)
            return 0L;

        _searchedForSelection = selection;

        var memory = Safe.Read(gc, static g => g.Memory, null);
        var cursorAddress = Safe.Read(gc, static g => g.IngameState.IngameUi.Cursor.Address, 0L);
        var bytes = memory == null || cursorAddress == 0L
            ? null
            : Safe.Read(() => memory.ReadBytes(cursorAddress, SearchBytes), null);

        if (bytes == null || bytes.Length < SearchBytes)
            return 0L;

        var failedOffset = CursorSelectedBaseItemTypeRowOffset;
        string foundMetadata = null;
        var foundRow = 0L;
        var foundAt = -1;

        for (var offset = 0; offset < SearchBytes; offset += 8)
        {
            var value = BitConverter.ToInt64(bytes, offset);

            if (currencyMetadataOfRow(value) is not { } metadata)
                continue;

            if (foundMetadata == null)
            {
                foundMetadata = metadata;
                foundRow = value;
                foundAt = offset;
            }
            else if (metadata != foundMetadata)
            {
                LastSearch = $"+0x{failedOffset:X} named no currency; the cursor holds more than one " +
                             $"(+0x{foundAt:X} and +0x{offset:X}), so nothing was taken";
                return 0L;
            }
        }

        if (foundMetadata == null)
        {
            LastSearch = $"+0x{failedOffset:X} named no currency, and nothing else in the cursor did";
            return 0L;
        }

        CursorSelectedBaseItemTypeRowOffset = foundAt;
        LastSearch = $"+0x{failedOffset:X} named no currency; moved to +0x{foundAt:X} ({foundMetadata})";
        DebugWindow.LogMsg($"[CraftUntilHighlighted] The selected currency's offset looked moved by a patch: {LastSearch}. " +
                           "Update Offsets.CursorSelectedBaseItemTypeRow.", 30f);

        return foundRow;
    }
}
