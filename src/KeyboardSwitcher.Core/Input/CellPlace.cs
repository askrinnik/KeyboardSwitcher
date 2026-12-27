namespace KeyboardSwitcher.Core.Input;

/// <summary>
/// A window in which Excel takes the text of a cell. The first letter goes to the grid with the selected cell, and then
/// Excel moves the focus to the editor of the cell, which is a separate window. So one word has two fields (FR-68).
/// </summary>
/// <param name="Workbook">The handle of the top window. Only inside of it the text can go on.</param>
/// <param name="IsEditor">Whether this is the editor and not the grid.</param>
public readonly record struct CellPlace(long Workbook, bool IsEditor);
