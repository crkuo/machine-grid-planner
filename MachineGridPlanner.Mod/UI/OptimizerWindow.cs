using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MachineGridPlanner.Core.Bags;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Presentation;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using MachineGridPlanner.Core.Snapshots;
using MachineGridPlanner.Mod.Storage;
using UnityEngine;

namespace MachineGridPlanner.Mod.UI
{
    /* The optimizer window for one machine: the board (current or optimized), the comparison table with the
     * settings, the Bag, and the search controls. It is rebuilt whole on every change the player makes; while a search runs only the
     * board, the comparison values and the status bar are updated, at most ten times a second
     */
    public sealed class OptimizerWindow
    {
        private static string[] StatNames => new[] { Loc.T("stat_performance"), Loc.T("stat_quality"), Loc.T("stat_efficiency") };
        // The comparison table's narrow first column
        private static string[] StatShortNames => new[] { Loc.T("stat_short_performance"), Loc.T("stat_short_quality"), Loc.T("stat_short_efficiency") };
        private static readonly StatMode[] AllModes = { StatMode.Auto, StatMode.Target, StatMode.Off };
        private enum CardFilter { All, Performance, Quality, Efficiency, Special, Placed }
        private static (CardFilter Filter, string Name)[] Filters => new[]
        {
            (CardFilter.All, Loc.T("filter_all")), (CardFilter.Performance, Loc.T("stat_performance")), (CardFilter.Quality, Loc.T("stat_quality")),
            (CardFilter.Efficiency, Loc.T("stat_efficiency")), (CardFilter.Special, Loc.T("filter_special")), (CardFilter.Placed, Loc.T("filter_placed")),
        };
        private const int Width = 1240;
        /* The board and the comparison table need this much, the table read in units with the game's Simplified Chinese names
         * ("生长速度", "53.7 毫升/晚") the most; the module list takes the rest of the width
         */
        private const float LeftWidth = 530f;
        private const int Height = 760;
        // The module list never gets shorter than this; it grows to the height of the left column
        private const float ListMinHeight = 430f;
        private const int ListBottomPadding = 30;
        private const float UpdateEvery = 0.1f;

        private readonly string windowId;
        private readonly MachineRules rules;
        private readonly ModuleDecoder decoder;
        private readonly SettingsRepository settingsRepo;
        private readonly BagRepository bagRepo;
        private readonly IBackgroundRunner runner;
        private readonly Func<Bag?> currentBag;
        private readonly Func<HashSet<long>?> currentLocks;
        private readonly Action saveLocks;
        private readonly Func<HashSet<long>?> currentRequired;
        // The finished layout's numbers on the modules it takes from storage, the backpack or other machines
        private readonly StorageMarkers markers;
        private readonly Action saveRequired;
        // Whether shortlisted modules sitting in other machines are candidates: one choice for every save, like the spare key
        private readonly string useOtherMachinesPref, inUnitsPref;
        // Wraps every button callback in the mod's endpoint, so a failure is logged and shown instead of lost in Unity's UI code
        private readonly Action<string, Action> endpoint;

        private MachineSnapshot machine = null!;
        private Func<long, CurrentItem?> currentItem = null!;
        private CandidatePool pool = null!;
        private ObjectiveSettings settings = null!;
        private BoardStats currentStats;
        private Vector2 position = new Vector2(0, 20);
        // Compact: only the board, see-through, to lay over the game's machine window while placing modules by hand
        private bool compact;
        // The game's language the window was built in
        private string shownLanguage = "";
        private bool builtCompact;
        private Vector2 compactPosition = new Vector2(-420f, 0f);
        private float opacity = 0.6f;
        // Sized to the board (7 x 52 px cells) with the frame's margins; the previous 420 x 430 left a strip below and to the right
        private const float CompactWidth = 400f, CompactHeight = 362f, MinOpacity = 0.2f;
        // The mod's own pixel art in Textures/Items, drawn by tools/icons/draw_title_icons.py
        private const string MinimizeIcon = "machine_grid_planner:title_minimize", MaximizeIcon = "machine_grid_planner:title_maximize";

        private bool showOptimized;
        private bool showBag = true;
        private CardFilter filter = CardFilter.All;
        private float clearArmedUntil = -1f;

        private ParallelSearch? search;
        private SearchProgress? latest;
        // The last finished search's result, kept until the inputs change
        private SearchProgress? result;
        private string? notice;
        private float nextUpdate;

        private CustomUIWindow? window;
        // The shape icons of the module list, drawn once the window is shown
        private readonly List<(string Id, Module Module)> icons = new List<(string, Module)>();
        private LayoutGridView? grid;
        // Reopening under the same id closes the old window, which runs its onClose: that is no player closing the window
        private bool rebuilding;
        private readonly Action<string> log;

        public OptimizerWindow(string modId, MachineRules rules, ModuleDecoder decoder, SettingsRepository settingsRepo, BagRepository bagRepo,
            IBackgroundRunner runner, Func<Bag?> currentBag, Func<HashSet<long>?> currentLocks, Action saveLocks,
            Func<HashSet<long>?> currentRequired, Action saveRequired, StorageMarkers markers, Action<string, Action> endpoint, Action<string> log)
        {
            this.log = log;
            windowId = modId + ".optimizer";
            this.rules = rules;
            this.decoder = decoder;
            this.settingsRepo = settingsRepo;
            this.bagRepo = bagRepo;
            this.runner = runner;
            this.currentBag = currentBag;
            this.currentLocks = currentLocks;
            this.saveLocks = saveLocks;
            this.currentRequired = currentRequired;
            this.markers = markers;
            this.saveRequired = saveRequired;
            useOtherMachinesPref = modId + ".use_other_machines";
            inUnitsPref = modId + ".in_units";
            this.endpoint = endpoint;
        }

        public bool IsOpen => window != null && window.IsAlive;

        public void Open(MachineSnapshot machine, Func<long, CurrentItem?> currentItem)
        {
            StopSearch();
            this.machine = machine;
            this.currentItem = currentItem;
            settings = settingsRepo.Load(machine.Name);
            showOptimized = false;
            compact = false;
            filter = CardFilter.All;
            InputsChanged(null);
            var bag = currentBag();
            if (bag != null) log($"Shortlist: {bag.Entries.Count} modules, {CountInOtherMachines(bag)} in other machines");
        }

        // The Bag changed outside the window (the wheel on a module): its candidates are rebuilt, and a running search is stopped
        public void BagChanged()
        {
            if (!IsOpen) return;
            InputsChanged(search != null || result != null ? Loc.T("bag_changed_restart") : null);
        }

        // Called every frame by the mod's component
        public void Tick()
        {
            if (IsOpen && Loc.Code != shownLanguage) Rebuild();
            markers.Tick();
            if (search == null || !IsOpen || Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + UpdateEvery;
            latest = search.Poll(NowMs());
            if (!latest.Finished) { ShowLive(latest); return; }
            search = null;
            log($"Search finished: {latest.Evaluated} boards, best {(latest.Best != null ? latest.BestScore?.ToString() : "none")}");
            if (latest.Error != null) throw new InvalidOperationException("The search failed: " + latest.Error.Message, latest.Error);
            result = latest.Best != null ? latest : null;
            notice = result == null ? Loc.T("no_layout_found") : MissingRequiredNotice(result.Best!);
            MarkModulesToFetch();
            Rebuild();
        }

        private void SetCompact(bool on)
        {
            compact = on;
            Rebuild();
        }

        // The board the full window shows (optimized or current), with an opacity slider and the expand icon to go back
        private void RebuildCompact()
        {
            var shown = Shown;
            var board = showOptimized && shown?.Best != null ? shown.Best : pool.Start;
            rebuilding = true;
            var b = CustomUIManager.Window(windowId, Loc.T("compact_title", MachineTitle), CustomUIManager.LAYER_OVERLAY)
                .UseMachineryStyle()
                .SetSize(CompactWidth, CompactHeight)
                .SetPosition(compactPosition)
                .SetDraggable(true)
                .SetCloseOnEscape(true)
                .OnClose(() => endpoint("close", OnPlayerClosed));
            rebuilding = false;
            b.BeginPanel(-1f, -1f, TextAnchor.MiddleLeft, 0f, 8f, "controls");
            b.BeginRow(8);
            b.AddLabel(Loc.T("opacity"));
            b.AddSlider(MinOpacity, 1f, opacity, value => endpoint("opacity", () => SetOpacity(value)), false, "opacity");
            b.End();
            b.End();
            LayoutGridView.Build(b, LayoutGridView.OverlayCellSize);
            window = b.Show();
            window.Get("controls").SetImageColor(Color.clear);
            // The row lines its children up at the top; the slider is shorter than the label, so centre them
            var row = window.Get("opacity").root.transform.parent.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            if (row != null) row.childAlignment = TextAnchor.MiddleLeft;
            grid = LayoutGridView.Bind(window, window.frame.titleText.font, _ => { }, LayoutGridView.OverlayCellSize);
            grid.Show(board, pool.Candidates, LockedIndexes());
            var expand = TitleButton.Add(window, MaximizeIcon, () => endpoint("expand", () => SetCompact(false)));
            SeeThrough.Apply(window, opacity,
                expand,
                window.frame.dragHandle != null ? window.frame.dragHandle.gameObject : null,
                window.frame.closeButton != null ? window.frame.closeButton.gameObject : null,
                window.Get("controls").root);
            FontFallback.Apply(window.root);
            CenterButtonLabels(window.root);
        }

        private void SetOpacity(float value)
        {
            opacity = Mathf.Clamp(value, MinOpacity, 1f);
            if (IsOpen && builtCompact) SeeThrough.SetOpacity(window!, opacity);
        }

        public void Close()
        {
            StopSearch();
            markers.Clear();
            CustomUIManager.Instance?.CloseWindow(windowId);
            window = null;
        }

        private void OnPlayerClosed()
        {
            if (rebuilding) return;
            StopSearch();
            markers.Clear();
            search = null;
            window = null;
        }

        private void StartSearch()
        {
            StopSearch();
            result = null;
            notice = null;
            var workers = Math.Max(1, Math.Min(8, Environment.ProcessorCount - 2));
            search = ParallelSearch.Start(pool.ToProblem(settings, currentLocks(), currentRequired()), workers, runner, Environment.TickCount, NowMs());
            log($"Search started on {machine.Name}: {pool.Candidates.Count} candidates, {workers} workers");
            showOptimized = true;
            Rebuild();
        }

        // Numbers the finished layout's modules that are not in this machine yet, where the player keeps them
        private void MarkModulesToFetch()
        {
            if (result?.Best == null) { markers.Clear(); return; }
            var labels = new Dictionary<long, string>();
            for (var c = 0; c < Board.CellCount; c++)
            {
                int i = result.Best[c];
                if (i < 0) continue;
                var candidate = pool.Candidates[i];
                if (candidate.Uid.HasValue && candidate.StartCells == null) labels[candidate.Uid.Value] = candidate.Label;
            }
            markers.Show(labels, window?.frame.titleText.font);
            log($"Marked {labels.Count} modules to fetch");
        }

        private void StopSearch()
        {
            search?.Stop();
            // Leave the polling to Tick: the search reports its final best once its workers have ended
        }

        // The Bag, the settings or the machine changed: the old result no longer answers the question
        private void InputsChanged(string? why)
        {
            if (search != null) { search.Stop(); search = null; }
            result = null;
            markers.Clear();
            latest = null;
            notice = why;
            var bag = currentBag() ?? new Bag(decoder);
            pool = CandidatePool.Build(machine, bag, rules, decoder, currentItem, UseOtherMachines);
            currentStats = new BoardStatsCalculator(pool.Candidates.Select(c => c.Module).ToList()).Calculate(pool.Start);
            Rebuild();
        }

        private SearchProgress? Shown => search != null ? latest : result;

        private void Rebuild()
        {
            if (window != null && window.IsAlive)
            {
                if (builtCompact) compactPosition = window.Rect.anchoredPosition;
                else position = window.Rect.anchoredPosition;
            }
            builtCompact = compact;
            shownLanguage = Loc.Code;
            if (compact) { RebuildCompact(); return; }
            var bag = currentBag();
            var shown = Shown;
            var board = showOptimized && shown?.Best != null ? shown.Best : pool.Start;
            var bestStats = shown?.Best != null ? shown.Stats : currentStats;

            rebuilding = true;
            var b = CustomUIManager.Window(windowId, Loc.T("window_title", MachineTitle), CustomUIManager.LAYER_PAPER)
                .UseMachineryStyle()
                .SetSize(Width, Height)
                .SetPosition(position)
                .SetDraggable(true)
                .SetCloseOnEscape(true)
                .OnClose(() => endpoint("close", OnPlayerClosed));
            rebuilding = false;

            b.AddLabel(Loc.T("path_line", machine.LocationPath, StageText(), pool.Candidates.Count), "path");
            b.BeginRow(16);

            // Left: board, comparison and settings
            // Panels rather than columns: a column's width cannot be set. Their backgrounds are cleared once shown
            b.BeginPanel(LeftWidth, -1f, TextAnchor.UpperLeft, 0f, 6f, "leftColumn");
            b.BeginRow(4);
            Tab(b, Loc.T("tab_optimized"), showOptimized, () => { showOptimized = true; Rebuild(); });
            Tab(b, Loc.T("tab_current"), !showOptimized, () => { showOptimized = false; Rebuild(); });
            b.AddLabel(showOptimized && shown?.Best == null ? Loc.T("note_not_optimized") : Loc.T("note_click_lock"), "boardNote");
            b.End();
            LayoutGridView.Build(b);
            if (HasUnits)
            {
                b.BeginRow(4);
                Tab(b, Loc.T(InUnits ? "units_on" : "units_off"), InUnits, () => SetInUnits(!InUnits));
                b.End();
            }
            BuildComparison(b);
            b.AddLabel("", "shared");
            b.AddLabel("", "limits");
            b.End();

            // Right: the Bag and the machine's own modules
            b.BeginPanel(-1f, -1f, TextAnchor.UpperLeft, 0f, 6f, "rightColumn");
            /* As tall as the left column, so the module list grows with it; the padding below keeps the list's end level with the stats
             * table's last row rather than the line under it, clear of the status line
             */
            foreach (var layout in b.Last.root.GetComponents<UnityEngine.UI.LayoutElement>()) layout.flexibleHeight = 1f;
            b.Last.root.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().padding.bottom = ListBottomPadding;
            b.BeginRow(4);
            Tab(b, Loc.T("tab_bag", bag?.Entries.Count ?? 0), showBag, () => { showBag = true; Rebuild(); });
            Tab(b, Loc.T("tab_machine", pool.Candidates.Count(c => c.StartCells != null)), !showBag, () => { showBag = false; Rebuild(); });
            b.End();
            b.AddLabel(bag == null
                ? Loc.T("bag_not_loaded")
                : Loc.T("bag_hint"), "bagHint");
            b.BeginRow(4);
            foreach (var (f, name) in Filters) Tab(b, name, filter == f, () => { filter = f; Rebuild(); });
            // With the filters, as it too decides which shortlist rows there are: off, the ones in other machines are left out of the list
            if (bag != null && bag.Entries.Count > 0)
            {
                b.AddFlexibleSpace();
                Tab(b, Loc.T(UseOtherMachines ? "other_machines_on" : "other_machines_off", CountInOtherMachines(bag)), UseOtherMachines,
                    () => SetUseOtherMachines(!UseOtherMachines));
            }
            b.End();
            icons.Clear();
            b.BeginScrollFlexible(ListMinHeight);
            foreach (var row in Rows(bag, shown?.Best)) BuildRow(b, row);
            b.End();
            b.End();

            b.End();

            // Bottom: status and controls, kept at the bottom of the window however tall the columns above are
            b.AddFlexibleSpace();
            b.BeginRow(10);
            b.AddLabel("", "status");
            b.AddProgressBar(0f, "stall");
            b.End();
            b.BeginRow(10);
            Button(b, search == null ? Loc.T("button_start") : Loc.T("button_restart"), StartSearch, "start");
            Button(b, Loc.T("button_stop"), () => { StopSearch(); Rebuild(); }, "stop");
            b.AddFlexibleSpace();
            Button(b, Time.unscaledTime < clearArmedUntil ? Loc.T("button_clear_confirm") : Loc.T("button_clear"), ClearBag, "clear");
            b.End();

            window = b.Show();
            TitleButton.Add(window, MinimizeIcon, () => endpoint("compact", () => SetCompact(true)));
            window.Get("leftColumn").SetImageColor(Color.clear);
            window.Get("rightColumn").SetImageColor(Color.clear);
            ThinScrollbars(window);
            LogScrollLayout(window);
            for (var stat = 0; stat < 3; stat++)
            {
                // Left as the game draws it when on Target; a darker, locked block otherwise
                if (settings.Modes[stat] != StatMode.Target) window.Get("target" + stat).SetInteractable(false).SetImageColor(Palette.LockedCell);
                // A stat that is Off does not count, so neither does its priority: the same dark, locked block
                if (settings.Modes[stat] == StatMode.Off)
                {
                    window.Get("priority" + stat).SetInteractable(false).SetImageColor(Palette.LockedCell);
                }
                else FlattenDropdown(window.Get("priority" + stat));
            }
            grid = LayoutGridView.Bind(window, window.Get("path").text.font, index => endpoint("board", () => ModuleClicked(index)));
            grid.Show(board, pool.Candidates, LockedIndexes());
            foreach (var (id, module) in icons) ShapeIcon.Draw(window.Get(id).image, module.Shape, Palette.Of(module.Color));
            FontFallback.Apply(window.root);
            CenterButtonLabels(window.root);
            window.Get("stop").SetInteractable(search != null);
            window.Get("clear").SetInteractable(bag != null && bag.Entries.Count > 0);
            ShowValues(bestStats);
            ShowStatus(shown);
        }

        // Column widths of the comparison table, shared by its header and its rows so they line up
        // Wide enough for "Remove" and "Unlock" in English
        private const float RowButton = 72f;
        /* The stat column fits a four-character reading name ("打印品质"); Now and Best a reading with its unit ("53.7 毫升/晚") and
         * Best's header on one line; the target and rank fields only hold a few digits
         */
        private const float StatCol = 62f, NowCol = 92f, AfterCol = 92f, ModeCol = 52f, TargetCol = 50f, PriorityCol = 46f, RowHeight = 30f;
        private const float ModeGap = 2f;

        private void BuildComparison(CustomUIBuilder b)
        {
            b.BeginRow(4);
            Cell(b, Loc.T("col_stat"), StatCol);
            Cell(b, Loc.T("col_current"), NowCol);
            Cell(b, Loc.T("col_optimized"), AfterCol);
            Cell(b, Loc.T("col_mode"), ModeCol * 3 + ModeGap * 2);
            Cell(b, Loc.T("col_target"), TargetCol);
            Cell(b, Loc.T("col_priority"), PriorityCol);
            b.End();
            foreach (var s in Enumerable.Range(0, 3).OrderBy(s => settings.Priority[s]).ThenBy(s => s))
            {
                var stat = s;
                var onTarget = settings.Modes[stat] == StatMode.Target;
                b.BeginRow(4, TextAnchor.MiddleLeft);
                // With the unit switch on, a stat with a reading of its own is named by it: Progress rather than Perf.
                var unit = InUnits ? UnitTargets.For(MachineType, stat) : null;
                Cell(b, unit != null ? Loc.T("unitname_" + unit.Key) : StatShortNames[stat], StatCol);
                Cell(b, "", NowCol, "now" + stat);
                Cell(b, "", AfterCol, "after" + stat);
                b.BeginRow(ModeGap, TextAnchor.MiddleLeft);
                foreach (var mode in AllModes)
                {
                    var m = mode;
                    Tab(b, ModeName(m), settings.Modes[stat] == m, () => SetMode(stat, m));
                    FixSize(b.Last, ModeCol, RowHeight);
                }
                b.End();
                // Only a stat on Target has a target: otherwise the field is an empty dark block
                b.AddInput("", onTarget ? TargetInputText(stat) : "", text => endpoint("target", () => SetTarget(stat, text)), "target" + stat);
                FixSize(b.Last, TargetCol, RowHeight);
                // An Off stat does not count, so it has no priority: the same empty, locked block as a target field off Target
                if (settings.Modes[stat] == StatMode.Off)
                    b.AddInput("", "", null, "priority" + stat);
                else
                    b.AddDropdown(new[] { "1", "2", "3" }, Math.Min(settings.Priority[stat], 3) - 1,
                        index => endpoint("priority", () => SetPriority(stat, index + 1)), "priority" + stat);
                FixSize(b.Last, PriorityCol, RowHeight);
                b.End();
            }
        }

        /* The official dropdown draws its arrow on a darker square a little taller than the field, which sticks out of the table row.
         * Only the field's own background is kept; the list it opens (the template) is left as the game draws it
         */
        private void FlattenDropdown(CustomUIElement element)
        {
            var dropdown = element.dropdown ?? throw new InvalidOperationException("The priority field has no dropdown");
            var hidden = new List<string>();
            foreach (var image in element.root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                if (image.gameObject == element.root || image.gameObject == dropdown.gameObject) continue;
                if (dropdown.template != null && image.transform.IsChildOf(dropdown.template)) continue;
                image.enabled = false;
                hidden.Add(image.gameObject.name);
            }
            if (!loggedDropdown)
            {
                loggedDropdown = true;
                log($"Dropdown {element.root.name}: field on {dropdown.gameObject.name}; hid {string.Join(", ", hidden)}");
            }
        }

        private bool loggedDropdown;

        // The official scroll view's bar is as thick as a button; the module list wants a slim one
        private const float ScrollbarWidth = 10f;

        /* Lays the official scroll view out by hand: the rows with the same small gap to the frame and to the bar, the bar the same
         * distance from the top and the bottom. The view would otherwise resize its viewport itself (and pad both sides)
         */
        private static void ThinScrollbars(CustomUIWindow window)
        {
            foreach (var scroll in window.root.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true))
            {
                if (scroll.verticalScrollbar == null || scroll.viewport == null || scroll.content == null) continue;
                scroll.verticalScrollbarVisibility = UnityEngine.UI.ScrollRect.ScrollbarVisibility.Permanent;

                var bar = (RectTransform)scroll.verticalScrollbar.transform;
                Place(bar, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-ScrollbarWidth - BarInset, BarInset), new Vector2(-BarInset, -BarInset));
                Place(scroll.viewport, Vector2.zero, Vector2.one, new Vector2(RowsGap, 0f), new Vector2(-ScrollbarWidth - BarInset - RowsGap, 0f));
                // The content spans the viewport's width; only its height follows the rows
                var content = scroll.content;
                content.anchorMin = new Vector2(0f, 1f);
                content.anchorMax = new Vector2(1f, 1f);
                content.pivot = new Vector2(0.5f, 1f);
                content.offsetMin = new Vector2(0f, content.offsetMin.y);
                content.offsetMax = new Vector2(0f, content.offsetMax.y);
                var fitter = content.GetComponent<UnityEngine.UI.ContentSizeFitter>();
                if (fitter != null) fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
                var rows = content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
                if (rows != null)
                {
                    rows.padding = new RectOffset(0, 0, rows.padding.top, rows.padding.bottom);
                    rows.childControlWidth = true;
                    rows.childForceExpandWidth = true;
                }

                // A dark track and a light handle
                var track = scroll.verticalScrollbar.GetComponent<UnityEngine.UI.Image>();
                if (track != null) track.color = Palette.LockedCell;
                var handle = scroll.verticalScrollbar.handleRect != null ? scroll.verticalScrollbar.handleRect.GetComponent<UnityEngine.UI.Image>() : null;
                if (handle != null) handle.color = Palette.Dim;
            }
        }

        private const float BarInset = 3f;
        // Between the frame and the rows on the left, and between the rows and the bar on the right
        private const float RowsGap = 6f;

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        // The scroll view's parts as laid out, into the log once a session: what to adjust when it looks wrong
        private bool layoutLogged;

        private void LogScrollLayout(CustomUIWindow window)
        {
            if (layoutLogged) return;
            layoutLogged = true;
            Canvas.ForceUpdateCanvases();
            foreach (var scroll in window.root.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true))
            {
                var lines = new System.Text.StringBuilder("Scroll layout");
                void Add(string what, RectTransform? r)
                {
                    if (r == null) { lines.Append($"\n  {what}: none"); return; }
                    var world = new Vector3[4];
                    r.GetWorldCorners(world);
                    lines.Append($"\n  {what}: rect {r.rect.width:F0}x{r.rect.height:F0} anchors {r.anchorMin}-{r.anchorMax} offsets {r.offsetMin}/{r.offsetMax} corners {world[0]}..{world[2]}");
                }
                Add("view", (RectTransform)scroll.transform);
                Add("viewport", scroll.viewport);
                Add("content", scroll.content);
                Add("bar", scroll.verticalScrollbar != null ? (RectTransform)scroll.verticalScrollbar.transform : null);
                if (scroll.content != null && scroll.content.childCount > 0) Add("first row", (RectTransform)scroll.content.GetChild(0));
                log(lines.ToString());
            }
        }

        // The official input and dropdown bring layout sizes of their own: these win over them
        /* The button prefab's label keeps its own alignment and side margins, which leave it off centre once a button is sized here
         * (or its text is shorter than the prefab expects): centred, no margins, one line
         */
        private static void CenterButtonLabels(GameObject root)
        {
            foreach (var button in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                /* A layout group on the button places the label itself, and its padding also sizes a button that fits its text:
                 * keep the padding (or the button shrinks to its text) but make it the same on both sides
                 */
                foreach (var group in button.GetComponentsInChildren<UnityEngine.UI.HorizontalOrVerticalLayoutGroup>(true))
                {
                    var side = Math.Max(group.padding.left, group.padding.right);
                    group.padding = new RectOffset(side, side, group.padding.top, group.padding.bottom);
                    group.childAlignment = TextAnchor.MiddleCenter;
                }
                foreach (var label in button.GetComponentsInChildren<TMPro.TMP_Text>(true))
                {
                    label.alignment = TMPro.TextAlignmentOptions.Center;
                    label.margin = Vector4.zero;
                    label.enableWordWrapping = false;
                    var rect = label.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = Vector2.zero;
                    rect.offsetMax = Vector2.zero;
                }
            }
        }

        private static void FixSize(CustomUIElement element, float width, float height)
        {
            var layouts = element.root.GetComponents<UnityEngine.UI.LayoutElement>();
            if (layouts.Length == 0) layouts = new[] { element.root.AddComponent<UnityEngine.UI.LayoutElement>() };
            foreach (var layout in layouts)
            {
                layout.layoutPriority = 10;
                layout.minWidth = layout.preferredWidth = width;
                layout.flexibleWidth = 0f;
                layout.minHeight = layout.preferredHeight = height;
                layout.flexibleHeight = 0f;
            }
        }

        /* A stat on Target shows in mint when the layout meets it and in orange when it does not; any other stat in mint when the
         * layout raises it. A row read in units shows the reading with its unit
         */
        private void ShowValues(BoardStats shownStats)
        {
            foreach (var row in ResultPresenter.Comparison(currentStats, shownStats, settings, MachineType, InUnits))
            {
                var color = row.Met == true ? Palette.Mint : row.Met == false ? Palette.Warn : row.Best > row.Current ? Palette.Mint : Palette.Text;
                window!.Get("now" + row.Stat).SetText(row.Unit != null ? UnitValue(row.Unit.Key, row.CurrentUnit, row.Unit) : row.CurrentText);
                window.Get("after" + row.Stat).SetText(row.Unit != null ? UnitValue(row.Unit.Key, row.BestUnit, row.Unit) : row.BestText).SetTextColor(color);
            }
            // Readings no row shows because they come from two stats (Mirage appeal, AgeWell and Deal Maker energy); hidden when none
            var shared = InUnits ? ResultPresenter.SharedUnits(MachineType, currentStats, shownStats) : Array.Empty<UnitRow>();
            window!.Get("shared").SetVisible(shared.Count > 0).SetText(string.Join(" · ", shared.Select(row =>
                Loc.T("unitname_" + row.Key) + " " + Loc.T("unitvalue_" + row.Key, Change(row)))));
            ShowLimits();
        }

        /* The most each scored stat could reach with these modules (StatBounds), so a target out of reach shows before any search.
         * The game rounds every bonus down, so the limit is shown rounded down too
         */
        private void ShowLimits()
        {
            var limits = StatBounds.UpperLimits(pool.ToProblem(settings, currentLocks(), currentRequired()));
            var items = Enumerable.Range(0, 3).Where(stat => settings.Modes[stat] != StatMode.Off).Select(stat =>
            {
                var limit = Math.Floor(limits[stat] + 1e-9);
                var target = settings.Modes[stat] == StatMode.Target ? settings.Targets[stat] : null;
                // With the unit switch on, in the reading the stat's row shows
                var unit = InUnits ? UnitTargets.For(MachineType, stat) : null;
                string name = unit != null ? Loc.T("unitname_" + unit.Key) : StatNames[stat], text, targetText;
                if (unit != null)
                {
                    text = UnitValue(unit.Key, UnitTargets.ReadingAt(MachineType!, stat, limit), unit);
                    targetText = target.HasValue ? UnitValue(unit.Key, settings.UnitTargets[stat] ?? UnitTargets.ReadingAt(MachineType!, stat, target.Value), unit) : "";
                }
                else
                {
                    text = (limit > 0 ? "+" : "") + limit.ToString(CultureInfo.InvariantCulture) + "%";
                    targetText = target.HasValue ? target.Value.ToString(CultureInfo.InvariantCulture) + "%" : "";
                }
                return target.HasValue && target.Value > limit ? Loc.T("limit_unreachable", name, text, targetText) : Loc.T("limit_item", name, text);
            }).ToList();
            window!.Get("limits").SetVisible(items.Count > 0).SetText(items.Count == 0 ? "" : Loc.T("limits_line", string.Join(" · ", items)));
        }

        /* What the target field shows. With the unit switch on and a reading of its own: the units the player typed, or what the percent
         * comes to. Otherwise the percent
         */
        private string TargetInputText(int stat)
        {
            var unit = InUnits ? UnitTargets.For(MachineType, stat) : null;
            var target = settings.Targets[stat];
            if (unit != null && target.HasValue)
                return Number(settings.UnitTargets[stat] ?? UnitTargets.ReadingAt(MachineType!, stat, target.Value), unit.Decimals, signed: false);
            return target?.ToString(CultureInfo.InvariantCulture) ?? "";
        }

        private string? MachineType => rules.TypeOf(machine.Name);
        private bool HasUnits => MachineUnits.Read(MachineType, default).Count > 0;

        // "624 ml/day"
        private static string UnitValue(string key, double value, UnitTarget unit) => Loc.T("unitvalue_" + key, Number(value, unit.Decimals, unit.Signed));

        // "8" when the layout shown changes nothing, "8 → 10" when it does
        private static string Change(UnitRow row)
        {
            string now = Number(row.Now, row.Decimals, row.Signed), after = Number(row.After, row.Decimals, row.Signed);
            return now == after ? now : now + " → " + after;
        }

        private static string Number(double value, int decimals, bool signed)
        {
            var text = value.ToString("F" + decimals, CultureInfo.InvariantCulture);
            return signed && value > 0 ? "+" + text : text;
        }

        private void ShowLive(SearchProgress progress)
        {
            if (compact)
            {
                if (progress.Best != null && showOptimized) grid!.Show(progress.Best, pool.Candidates, LockedIndexes());
                return;
            }
            if (progress.Best != null && showOptimized)
            {
                grid!.Show(progress.Best, pool.Candidates, LockedIndexes());
                ShowValues(progress.Stats);
                window!.Get("boardNote").SetText(Loc.T("note_click_lock"));
            }
            ShowStatus(progress);
        }

        private void ShowStatus(SearchProgress? progress)
        {
            string text;
            if (search != null && progress != null)
                text = Loc.T("status_searching", progress.Evaluated.ToString("N0"), search.WorkerCount);
            else if (progress != null)
                text = Loc.T("status_done", progress.Evaluated.ToString("N0")) + (notice != null ? " · " + notice : "");
            else
                text = notice ?? Loc.T("status_idle");
            window!.Get("status").SetText(text);
            var stall = search != null && progress != null ? (float)progress.StallProgress : 0f;
            window.Get("stall").SetProgress(stall, search != null ? Loc.T("stall_hint") : "");
        }

        private sealed class ModuleRow
        {
            public ModuleRow(Module module, string name, string label, string location, bool removable, int? bagNumber, bool placed, string? excluded,
                Candidate? inMachine, bool locked, bool? required = null)
            {
                Required = required;
                InMachine = inMachine;
                Locked = locked;
                Module = module;
                Name = name;
                Label = label;
                Location = location;
                Removable = removable;
                BagNumber = bagNumber;
                Placed = placed;
                Excluded = excluded;
            }

            public Module Module { get; }
            // The game's name for it, in the game's language
            public string Name { get; }
            public string Label { get; }
            public string Location { get; }
            public bool Removable { get; }
            public int? BagNumber { get; }
            public bool Placed { get; }
            // Why the optimizer leaves this Bag module out, or null when it is a candidate
            public string? Excluded { get; }
            // The candidate when the module is in this machine (only those can be locked)
            public Candidate? InMachine { get; }
            public bool Locked { get; }
            // For a shortlisted module that can come into this machine: whether the player requires it; null when it cannot
            public bool? Required { get; }
        }

        private IEnumerable<ModuleRow> Rows(Bag? bag, Board? best)
        {
            var placed = new HashSet<int>();
            var locks = currentLocks();
            if (best != null)
                for (var c = 0; c < Board.CellCount; c++)
                    if (best[c] >= 0) placed.Add(best[c]);

            IEnumerable<ModuleRow> rows;
            if (showBag)
            {
                var here = HereUids();
                rows = (bag?.Entries ?? (IReadOnlyList<BagEntry>)Array.Empty<BagEntry>())
                    .Where(entry => UseOtherMachines || here.Contains(entry.Uid) || !CandidatePool.IsInAnotherMachine(currentItem(entry.Uid)))
                    .Select(entry =>
                {
                    var index = IndexOf(c => c.BagNumber == entry.Number);
                    var why = index >= 0 ? null : WhyNotACandidate(entry);
                    var module = index >= 0 ? pool.Candidates[index].Module : decoder.Decode(entry.Snapshot, stuck: false)!;
                    var location = index >= 0 ? pool.Candidates[index].LocationPath : entry.LocationPath;
                    var inMachine = index >= 0 && pool.Candidates[index].StartCells != null ? pool.Candidates[index] : null;
                    bool? isRequired = index >= 0 && inMachine == null ? CandidatePool.IsRequired(pool.Candidates[index], currentRequired()) : (bool?)null;
                    return new ModuleRow(module, GameName(entry.Uid, module), "#" + entry.Number, location, true, entry.Number, placed.Contains(index), why,
                        inMachine, inMachine != null && CandidatePool.IsLockedHere(inMachine, locks), isRequired);
                });
            }
            else
            {
                rows = pool.Candidates.Select((c, i) => (c, i)).Where(p => p.c.StartCells != null)
                    .Select(p => new ModuleRow(p.c.Module, GameName(p.c.Uid, p.c.Module), p.c.Label, p.c.LocationPath, false, p.c.BagNumber, placed.Contains(p.i), null,
                        p.c, CandidatePool.IsLockedHere(p.c, locks)));
            }
            return rows.Where(Matches);
        }

        private HashSet<int> LockedIndexes()
        {
            var locks = currentLocks();
            return new HashSet<int>(Enumerable.Range(0, pool.Candidates.Count).Where(i => CandidatePool.IsLockedHere(pool.Candidates[i], locks)));
        }

        // A click on the board: lock or unlock the module, if it is one of this machine's
        private void ModuleClicked(int index)
        {
            log($"Board click on {pool.Candidates[index].Label}");
            var candidate = pool.Candidates[index];
            if (candidate.StartCells != null && candidate.Uid.HasValue) { ToggleLock(candidate.Uid.Value); return; }
            notice = Loc.T("not_in_machine_lock", candidate.Label);
            ShowStatus(Shown);
        }

        // Lock or unlock a module of this machine: a locked one stays in it, the search only moves it around
        private void ToggleLock(long uid)
        {
            var locks = currentLocks() ?? throw new InvalidOperationException("The locks are not loaded");
            var nowLocked = !locks.Remove(uid);
            if (nowLocked) locks.Add(uid);
            saveLocks();
            log($"{(nowLocked ? "Locked" : "Unlocked")} uid {uid} in {machine.Name}; {locks.Count} locked");
            InputsChanged(null);
        }

        private bool UseOtherMachines => PlayerPrefs.GetInt(useOtherMachinesPref, 1) == 1;

        // The unit switch: the stats table in the machine's own units rather than percent. One setting for every machine; it changes no target
        private bool InUnits => HasUnits && PlayerPrefs.GetInt(inUnitsPref, 0) == 1;

        private void SetInUnits(bool on)
        {
            PlayerPrefs.SetInt(inUnitsPref, on ? 1 : 0);
            Rebuild();
        }

        private void SetUseOtherMachines(bool use)
        {
            PlayerPrefs.SetInt(useOtherMachinesPref, use ? 1 : 0);
            log($"Modules in other machines: {(use ? "used" : "not used")}");
            InputsChanged(null);
        }

        // Shortlisted modules that sit in another machine and could come here (stuck ones never can)
        private int CountInOtherMachines(Bag bag)
        {
            var here = HereUids();
            return bag.Entries.Count(e =>
            {
                var current = currentItem(e.Uid);
                return !here.Contains(e.Uid) && CandidatePool.IsInAnotherMachine(current) && !current!.StuckInMachine;
            });
        }

        // The modules in this machine's bay
        private HashSet<long> HereUids() =>
            new HashSet<long>(pool.Candidates.Where(c => c.StartCells != null && c.Uid.HasValue).Select(c => c.Uid!.Value));

        // The same tests CandidatePool.Build makes, in words
        private string WhyNotACandidate(BagEntry entry)
        {
            var current = currentItem(entry.Uid);
            if (current != null && current.StuckInMachine) return Loc.T("why_stuck");
            var module = decoder.Decode(current?.Item ?? entry.Snapshot, stuck: false);
            if (module == null) return Loc.T("why_not_module");
            if (!rules.Fits(module, machine.Name)) return Loc.T("why_not_fit");
            return Loc.T("why_reopen");
        }

        private int IndexOf(Func<Candidate, bool> match)
        {
            for (var i = 0; i < pool.Candidates.Count; i++)
                if (match(pool.Candidates[i])) return i;
            return -1;
        }

        private bool Matches(ModuleRow card) => filter switch
        {
            CardFilter.Performance => card.Module.BaseStats.Performance > 0,
            CardFilter.Quality => card.Module.BaseStats.Quality > 0,
            CardFilter.Efficiency => card.Module.BaseStats.Efficiency > 0,
            CardFilter.Special => rules.IsSpecial(card.Module),
            CardFilter.Placed => card.Placed,
            _ => true,
        };

        // One line per module: its shape, label, name (and where it is), stats, and a remove button in the Bag
        private void BuildRow(CustomUIBuilder b, ModuleRow row)
        {
            var iconId = "icon" + icons.Count;
            icons.Add((iconId, row.Module));
            b.BeginPanel(-1, 50, TextAnchor.MiddleLeft, 4, 0);
            b.BeginRow(8, TextAnchor.MiddleLeft);
            b.AddImage((Sprite)null!, ShapeIcon.Size, ShapeIcon.Size, iconId);
            b.Last.SetFixedWidth(ShapeIcon.Size);
            Cell(b, row.Label, 40);
            b.Last.SetTextColor(row.Placed ? Palette.Mint : Palette.Text);
            // Name and, under it, where the module is: one line each, cut with "…" rather than wrapped into the next row
            var note = row.Locked ? $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.Mint)}>{Loc.T("locked_here")}</color>"
                : row.Required == true ? $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.Mint)}>{Loc.T("note_required", WhereElse(row.Location))}</color>"
                : row.Excluded != null ? $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.Warn)}>{row.Excluded}</color>"
                : row.InMachine == null ? $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.Dim)}>{WhereElse(row.Location)}</color>"
                : "";
            Cell(b, note.Length > 0 ? $"{row.Name}\n<size=80%>{note}</size>" : row.Name, 220);
            SingleLines(b.Last);
            // What the module gives by itself, after its own effects (Overload, Degrading...), as the game's tooltip shows it
            var s = ItemStats.Internal(row.Module);
            Cell(b, $"{Whole(s.Performance)} / {Whole(s.Quality)} / {Whole(s.Efficiency)}", 130);
            SingleLines(b.Last);
            // The buttons sit at the row's right end
            b.AddFlexibleSpace();
            if (row.InMachine?.Uid != null)
            {
                var uid = row.InMachine.Uid.Value;
                Button(b, row.Locked ? Loc.T("button_unlock") : Loc.T("button_lock"), () => ToggleLock(uid), null, RowButton);
            }
            if (row.Required.HasValue && row.BagNumber.HasValue)
            {
                var uid = currentBag()!.Entries.First(e => e.Number == row.BagNumber.Value).Uid;
                Button(b, row.Required.Value ? Loc.T("button_unrequire") : Loc.T("button_require"), () => ToggleRequired(uid), null, RowButton);
            }
            if (row.Removable && row.BagNumber.HasValue)
            {
                var number = row.BagNumber.Value;
                Button(b, Loc.T("button_remove"), () => RemoveFromBag(number), null, RowButton);
            }
            b.End();
            b.End();
        }

        private void SetMode(int stat, StatMode mode)
        {
            var modes = (StatMode[])settings.Modes.Clone();
            var targets = (double?[])settings.Targets.Clone();
            modes[stat] = mode;
            // A stat put on Target starts from what the machine has now
            if (mode == StatMode.Target && !targets[stat].HasValue)
                targets[stat] = Math.Truncate(Objective.Value(currentStats.Totals, stat));
            SaveSettings(new ObjectiveSettings(modes, targets, settings.Priority, settings.UnitTargets));
        }

        /* With the unit switch on, a stat with a reading of its own takes its target in that reading: kept as typed, and the search gets
         * the least percent that reaches it. Otherwise the target is a percent, and any target typed in units is dropped
         */
        private void SetTarget(int stat, string text)
        {
            var trimmed = text.Trim().TrimEnd('%').Trim();
            if (trimmed.Length == 0 || !double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                notice = Loc.T("target_needs_number", StatNames[stat]);
                Rebuild();
                return;
            }
            var modes = (StatMode[])settings.Modes.Clone();
            var targets = (double?[])settings.Targets.Clone();
            var unitTargets = (double?[])settings.UnitTargets.Clone();
            modes[stat] = StatMode.Target;
            var unit = InUnits ? UnitTargets.For(MachineType, stat) : null;
            if (unit != null)
            {
                var percent = UnitTargets.ToPercent(MachineType!, stat, value);
                if (!percent.HasValue)
                {
                    notice = Loc.T("target_out_of_reach", Loc.T("unitname_" + unit.Key) + " " + UnitValue(unit.Key, value, unit));
                    Rebuild();
                    return;
                }
                targets[stat] = percent.Value;
                unitTargets[stat] = value;
            }
            else
            {
                targets[stat] = value;
                unitTargets[stat] = null;
            }
            SaveSettings(new ObjectiveSettings(modes, targets, settings.Priority, unitTargets));
        }

        private void SetPriority(int stat, int rank)
        {
            var priority = (int[])settings.Priority.Clone();
            priority[stat] = rank;
            SaveSettings(new ObjectiveSettings(settings.Modes, settings.Targets, priority, settings.UnitTargets));
        }

        private void SaveSettings(ObjectiveSettings changed)
        {
            settings = changed;
            settingsRepo.Save(machine.Name, settings);
            InputsChanged(null);
        }

        private void RemoveFromBag(int number)
        {
            var bag = currentBag() ?? throw new InvalidOperationException("The Bag is not loaded");
            var uid = bag.Entries.First(e => e.Number == number).Uid;
            bag.Remove(number);
            bagRepo.Save(bag);
            ForgetRequired(new[] { uid });
            InputsChanged(null);
        }

        // Two presses within three seconds, so one stray click does not empty the Bag
        private void ClearBag()
        {
            var bag = currentBag() ?? throw new InvalidOperationException("The Bag is not loaded");
            if (Time.unscaledTime >= clearArmedUntil)
            {
                clearArmedUntil = Time.unscaledTime + 3f;
                Rebuild();
                return;
            }
            clearArmedUntil = -1f;
            var uids = bag.Entries.Select(e => e.Uid).ToList();
            foreach (var number in bag.Entries.Select(e => e.Number).ToList()) bag.Remove(number);
            bagRepo.Save(bag);
            ForgetRequired(uids);
            InputsChanged(Loc.T("bag_cleared"));
        }

        // Require a shortlisted module on the board, or not any more
        private void ToggleRequired(long uid)
        {
            var required = currentRequired() ?? throw new InvalidOperationException("The required modules are not loaded");
            var nowRequired = !required.Remove(uid);
            if (nowRequired) required.Add(uid);
            saveRequired();
            log($"{(nowRequired ? "Required" : "No longer required")}: uid {uid}; {required.Count} required");
            InputsChanged(null);
        }

        // A module off the shortlist is no longer required
        private void ForgetRequired(IEnumerable<long> uids)
        {
            var required = currentRequired() ?? throw new InvalidOperationException("The required modules are not loaded");
            var changed = false;
            foreach (var uid in uids) changed |= required.Remove(uid);
            if (changed) saveRequired();
        }

        // Required modules the finished search could not fit (the board had no room for them), or null when all are on it
        private string? MissingRequiredNotice(Board best)
        {
            var onBoard = new HashSet<int>(Enumerable.Range(0, Board.CellCount).Select(c => (int)best[c]).Where(i => i >= 0));
            var missing = pool.Candidates.Select((c, i) => (c, i))
                .Where(p => CandidatePool.IsRequired(p.c, currentRequired()) && !onBoard.Contains(p.i)).Select(p => p.c.Label).ToList();
            return missing.Count == 0 ? null : Loc.T("required_no_room", string.Join(", ", missing));
        }

        private void Tab(CustomUIBuilder b, string text, bool selected, Action onClick)
        {
            Button(b, text, onClick, null);
            if (!selected) return;
            b.Last.SetImageColor(Palette.Selected);
            b.Last.SetTextColor(Palette.Mint);
        }

        private void Button(CustomUIBuilder b, string text, Action onClick, string? id, float width = -1f)
        {
            b.AddButton(text, () => endpoint(text, onClick), id!);
            if (width > 0) b.Last.SetPreferredSize(width, 28);
        }

        private static void Cell(CustomUIBuilder b, string text, float width, string? id = null)
        {
            b.AddLabel(text, id!);
            b.Last.SetFixedWidth(width);
        }

        private static void SingleLines(CustomUIElement label)
        {
            label.text.enableWordWrapping = false;
            label.text.overflowMode = TMPro.TextOverflowModes.Ellipsis;
        }

        private string StageText() => machine.UpgradeStage.HasValue ? Loc.T("stage", machine.UpgradeStage.Value) : Loc.T("stage_unknown");

        private static string Whole(double value)
        {
            var whole = (long)Math.Truncate(value);
            return (whole > 0 ? "+" : "") + whole.ToString(CultureInfo.InvariantCulture);
        }

        // Where a module outside this machine is. Two machines can share a name and a place (two 3D printers in one storage)
        private string WhereElse(string location) =>
            location == machine.LocationPath ? Loc.T("in_other", LastPart(location)) : Loc.T("in_place", LastPart(location));

        // The machine as the game names it (the last part of its path), in the game's language
        private string MachineTitle => LastPart(machine.LocationPath);

        // The game's own name for a module (its display name, in the game's language); the rules' English name when it is gone
        private string GameName(long? uid, Module module) =>
            uid.HasValue ? currentItem(uid.Value)?.DisplayName ?? module.DisplayName : module.DisplayName;

        private static string ModeName(StatMode mode) => mode switch
        {
            StatMode.Auto => Loc.T("mode_auto"),
            StatMode.Target => Loc.T("mode_target"),
            _ => Loc.T("mode_off"),
        };

        private static string LastPart(string path)
        {
            var i = path.LastIndexOf(" > ", StringComparison.Ordinal);
            return i < 0 ? path : path.Substring(i + 3);
        }

        private static long NowMs() => (long)(Time.realtimeSinceStartupAsDouble * 1000);
    }
}
