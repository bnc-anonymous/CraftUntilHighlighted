namespace CraftUntilHighlighted;

/// <summary>
/// Every offset this plugin reads the client's memory at that ExileCore2 does not expose, and how to repair them after a
/// patch. The same arrangement as AutoExpedition's Offsets. Anything ExileCore2 already reads through a property is read
/// through that property and is not here.
///
/// ExileCore2's Cursor gives Action, Clicks, ActionString and ActionSound, and its internal cursor structure, whose
/// field offsets its protected GameOffsets2 scrambles, surfaces nothing else (checked against ExileCore2_260907,
/// 2026-10-27). Everything else this plugin reads goes through ExileCore2's properties, which its maintainer keeps
/// working across patches; these are ours to maintain.
///
/// ## What they are
///
/// While a currency is right-clicked for use, the cursor element holds a reference to the selected stack's row in
/// BaseItemTypes.dat: a pointer to the row, then a pointer to the file. Files.BaseItemTypes.ContentsAddr, keyed by row
/// address, turns the first into a BaseItemType with a name. Read by SelectedCurrency.
///
/// Measured on the 1.0 client (dumps 2026-12-20 00:01:40, Chaos Orb right-clicked, and 00:01:54, Exalted Orb): +0x3E8
/// held 0x30F80880457 and 0x30F808819BA, unaligned as packed rows are, and +0x3F0 held the same pointer in both, to an
/// object whose +0x8 reads "Data/Balance/BaseItemTypes.dat". Between the two dumps only +0x028, +0x060, +0x550 (one
/// pointer), +0x100, +0x3E8, the action id at +0x3F8, the sound path at +0x420 and +0x448 changed.
///
/// Before the 1.0 client the cursor held the base item type's 4-byte hash instead, at +0x484, for
/// Files.BaseItemTypes.GetByHash: 0x7353DDF9 for every Chaos Orb stack, 0x4D3DD7C9 for the Greater Chaos Orb and
/// 0xE1F44ED0 for the Perfect Chaos Orb (dumps 2026-10-27 10:51 to 10:58). On the 1.0 client +0x484 reads 0 and no
/// 4-byte value in the element's first 0x600 bytes names a base item type.
///
/// ## When one breaks
///
/// OffsetRepair notices a moved offset and, where it can, finds it again for the session and logs the new offset; copy
/// it here so the next session starts with it. By hand: right-click a currency, press the dump key, and read "Raw cursor
/// memory" (RawCursorProbe), which lists every 8 bytes of the cursor element that are a BaseItemTypes row; the offset
/// whose line names the selected currency, and changes when another is selected, is CursorSelectedBaseItemTypeRow.
/// </summary>
internal static class Offsets
{
    /// <summary>
    /// The cursor element + this is a pointer to the selected stack's row in BaseItemTypes.dat, for
    /// Files.BaseItemTypes.ContentsAddr. The pointer to the file follows it.
    /// </summary>
    public const int CursorSelectedBaseItemTypeRow = 0x3E8;
}
