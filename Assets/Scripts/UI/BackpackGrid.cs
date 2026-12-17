using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Places the stacks of a bag in a grid of squares. Something bulky gets one wide tile, so its squares have to be next to each other in a row.
/// Smaller things fill the gaps that leaves.
/// </summary>
public static class BackpackGrid
{
    /// <summary>Draws the first <paramref name="space"/> cells and writes down which stack each one shows (-1 for none).</summary>
    public static void Draw(Inventory bag, BackpackSlot[] cells, int[] stackAt, int space, int columns, int selected, int faint = -1)
    {
        List<int> stacks = Enumerable.Range(0, bag.StackCount).Where(i => !bag.GetSlot(i).IsEmpty && !bag.GetSlot(i).worn).ToList();
        int Size(int stack) => bag.GetSlot(stack).item.SlotCost;

        // In the order you put them. If the big ones don't fit any more like that, they go first
        if (!Place(stacks, Size, stackAt, space, columns, false))
            Place(stacks.OrderByDescending(Size), Size, stackAt, space, columns, true);

        for (int c = 0; c < space; c++)
        {
            int stack = stackAt[c];
            if (stack < 0) { cells[c].Refresh(null, false); continue; }
            int first = Array.IndexOf(stackAt, stack), size = Size(stack), part = 1;
            for (int i = first; i < c; i++) if (stackAt[i] == stack) part++;
            bool wide = first % columns + size <= columns && first + size <= space && stackAt[first + size - 1] == stack;
            cells[c].Refresh(bag.GetSlot(stack), stack == selected, wide ? part == 1 ? size : 0 : 1, wide ? 1 : part, stack == faint);
        }
    }

    static bool Place(IEnumerable<int> stacks, Func<int, int> size, int[] stackAt, int space, int columns, bool split)
    {
        Array.Fill(stackAt, -1, 0, space);
        foreach (int stack in stacks)
        {
            int n = size(stack), at = 0;
            while (at < space && !Free(stackAt, at, n, space, columns)) at++;
            if (at < space) Array.Fill(stackAt, stack, at, n);
            else if (!split) return false;
            else // no row has room for it in one piece
                for (int c = 0; c < space && n > 0; c++)
                    if (stackAt[c] < 0) { stackAt[c] = stack; n--; }
        }
        return true;
    }

    static bool Free(int[] stackAt, int at, int n, int space, int columns)
    {
        if (at % columns + n > columns || at + n > space) return false;
        for (int i = at; i < at + n; i++) if (stackAt[i] >= 0) return false;
        return true;
    }
}
