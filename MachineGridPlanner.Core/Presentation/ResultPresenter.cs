using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using MachineGridPlanner.Core.Shapes;

namespace MachineGridPlanner.Core.Presentation
{
    /* What the window shows of a result, worked out apart from drawing it: the comparison table, the placement list and the targets.
     * Stats are numbered 0 Performance, 1 Quality, 2 Efficiency; their names depend on the game's language and are the window's
     */
    public static class ResultPresenter
    {
        // The website's formatStatValue: truncated toward zero, "+" before a positive value
        public static string FormatStat(double value)
        {
            var whole = (long)System.Math.Truncate(value);
            return (whole > 0 ? "+" : "") + whole.ToString(CultureInfo.InvariantCulture) + "%";
        }

        // One row per stat, most important first
        public static IReadOnlyList<ComparisonRow> Comparison(BoardStats current, BoardStats best, ObjectiveSettings settings) =>
            Enumerable.Range(0, 3).OrderBy(s => settings.Priority[s]).ThenBy(s => s).Select(s =>
            {
                var now = Objective.Value(current.Totals, s);
                var after = Objective.Value(best.Totals, s);
                var mode = settings.Modes[s];
                return new ComparisonRow(s, now, after, FormatStat(now), FormatStat(after), mode, mode == StatMode.Target ? settings.Targets[s] : null);
            }).ToList();

        // Every stat on Target, with whether the board meets it
        public static IReadOnlyList<TargetResult> Targets(BoardStats stats, ObjectiveSettings settings) =>
            Enumerable.Range(0, 3).Where(s => settings.Modes[s] == StatMode.Target && settings.Targets[s].HasValue).Select(s =>
            {
                var value = Objective.Value(stats.Totals, s);
                var target = settings.Targets[s]!.Value;
                return new TargetResult(s, target, value, value >= target);
            }).ToList();

        // The machine's stats in its own units, now and with the best layout; none for a machine without units
        public static IReadOnlyList<UnitRow> Units(string? machineType, BoardStats current, BoardStats best) =>
            MachineUnits.Read(machineType, current.Totals).Zip(MachineUnits.Read(machineType, best.Totals),
                (now, after) => new UnitRow(now.Key, now.Value, after.Value, now.Decimals, now.Signed)).ToList();

        // Each module on the board, in reading order of its top-left cell
        public static IReadOnlyList<PlacementRow> Placements(Board board, IReadOnlyList<Candidate> candidates)
        {
            var cellsOf = new SortedDictionary<int, List<int>>();
            for (var c = 0; c < Board.CellCount; c++)
            {
                int m = board[c];
                if (m < 0) continue;
                if (!cellsOf.TryGetValue(m, out var cells)) cellsOf[m] = cells = new List<int>();
                cells.Add(c);
            }
            return cellsOf.OrderBy(pair => pair.Value[0]).Select(pair =>
            {
                var candidate = candidates[pair.Key];
                var anchor = pair.Value[0];
                var orientation = ModuleShapes.OrientationIndexOf(candidate.Module.Shape, pair.Value);
                if (orientation < 0)
                    throw new System.ArgumentException($"{candidate.Label} covers cells {string.Join(",", pair.Value)}, none of its shape's orientations", nameof(board));
                return new PlacementRow(candidate.Label, candidate.Module.DisplayName, anchor % Board.Width, anchor / Board.Width, orientation);
            }).ToList();
        }
    }

    public sealed class ComparisonRow
    {
        public ComparisonRow(int stat, double current, double best, string currentText, string bestText, StatMode mode, double? target)
        {
            Stat = stat;
            Current = current;
            Best = best;
            CurrentText = currentText;
            BestText = bestText;
            Mode = mode;
            Target = target;
        }

        public int Stat { get; }
        public double Current { get; }
        public double Best { get; }
        public string CurrentText { get; }
        public string BestText { get; }
        public StatMode Mode { get; }
        // Only on Target
        public double? Target { get; }
    }

    public sealed class TargetResult
    {
        public TargetResult(int stat, double target, double value, bool met)
        {
            Stat = stat;
            Target = target;
            Value = value;
            Met = met;
        }

        public int Stat { get; }
        public double Target { get; }
        public double Value { get; }
        public bool Met { get; }
    }

    public sealed class PlacementRow
    {
        public PlacementRow(string label, string name, int x, int y, int orientation)
        {
            Label = label;
            Name = name;
            X = x;
            Y = y;
            Orientation = orientation;
        }

        public string Label { get; }
        public string Name { get; }
        // The module's top-left cell (its first in reading order)
        public int X { get; }
        public int Y { get; }
        public string Position => $"({X},{Y})";
        // Index into ModuleShapes.Orientations(shape), the website's numbering
        public int Orientation { get; }
    }

    // A reading of the machine in its own units, now and with the best layout
    public sealed class UnitRow
    {
        public UnitRow(string key, double now, double after, int decimals, bool signed)
        {
            Key = key;
            Now = now;
            After = after;
            Decimals = decimals;
            Signed = signed;
        }

        // MachineUnits' key: what the reading is
        public string Key { get; }
        public double Now { get; }
        public double After { get; }
        public int Decimals { get; }
        public bool Signed { get; }
    }
}
