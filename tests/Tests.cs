using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using MaterialScreen;

internal static class Tests
{
    private static int _passed;
    private static int _failed;

    private static void Check(bool condition, string name)
    {
        if (condition)
        {
            _passed++;
            Console.WriteLine("PASS  " + name);
        }
        else
        {
            _failed++;
            Console.WriteLine("FAIL  " + name);
        }
    }

    private static void Eq(object expected, object actual, string name)
    {
        bool equal = object.Equals(expected, actual);
        if (!equal)
        {
            Console.WriteLine("      expected: " + (expected ?? "<null>") + " | actual: " + (actual ?? "<null>"));
        }

        Check(equal, name);
    }

    private static void Throws<T>(Action action, string name) where T : Exception
    {
        try
        {
            action();
            Check(false, name + " (no exception)");
        }
        catch (T)
        {
            Check(true, name);
        }
        catch (Exception ex)
        {
            Console.WriteLine("      unexpected: " + ex.GetType().Name + ": " + ex.Message);
            Check(false, name + " (wrong exception type)");
        }
    }

    private static int Main(string[] args)
    {
        try
        {
            string fixture = args.Length > 0
                ? args[0]
                : Path.Combine(Environment.CurrentDirectory, @"tests\fixtures\material_list_sample.txt");
            TestParser(fixture);
            TestFormatting();
            TestHotkeyConfig();
            TestQueue();
            TestUpdateSort();
            TestRestoreAndMerge();
            TestIgnoreWorkflow();
            TestPersistence();
            TestWindowPlacement();
            TestScanner();
            TestDesktopShortcut();
            TestMinecraftTextures();
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("UNHANDLED  " + ex);
        }

        Console.WriteLine();
        Console.WriteLine("Result: " + _passed + " passed, " + _failed + " failed");
        return _failed == 0 ? 0 : 1;
    }

    private static void TestParser(string fixture)
    {
        ParsedMaterialList parsed = MaterialListParser.ParseFile(fixture);
        Eq(29, parsed.Items.Count, "sample: 29 material rows");
        Eq("示例投影", parsed.Title, "sample: title extracted from header");
        Eq("平滑石头台阶", parsed.Items[0].Name, "sample: first item name");
        Eq(1575L, parsed.Items[0].Total, "sample: first item total");
        Eq(1250L, parsed.Items.Single(x => x.Name == "脚手架").Total, "sample: scaffolding total");
        Eq(105L, parsed.Items.Single(x => x.Name == "石砖楼梯").Total, "sample: stone brick stairs total");
        Eq("雕刻南瓜", parsed.Items[28].Name, "sample: last item name");
        Eq(1L, parsed.Items[28].Total, "sample: last item total");

        string[] lines =
        {
            "+------+-------+",
            "| 放置原理图'测试农场'的材料列表 |",
            "+------+-------+",
            "| Item | Total | Missing |",
            "+------+-------+",
            "| 石头 | 1,575 | 0 |",
            "| 石头 | 25 | 0 |",
            "| 沙子 | 64 | 0 |",
            "+------+-------+"
        };
        ParsedMaterialList custom = MaterialListParser.ParseLines(lines, "fallback");
        Eq("测试农场", custom.Title, "parser: title quoted part");
        Eq(2, custom.Items.Count, "parser: repeated names aggregate");
        Eq(1600L, custom.Items[0].Total, "parser: aggregate totals and thousands comma");
        Eq("沙子", custom.Items[1].Name, "parser: next item preserved");

        ParsedMaterialList curly = MaterialListParser.ParseLines(new[]
        {
            "| 放置原理图“你好世界”的材料列表 |",
            "| 圆石 | 3 |"
        }, "fallback");
        Eq("你好世界", curly.Title, "parser: curly quote title");

        string csvFixture = Path.Combine(Path.GetDirectoryName(fixture), "material_list_sample.csv");
        ParsedMaterialList csvFile = MaterialListParser.ParseFile(csvFixture);
        Eq("material_list_sample.csv", csvFile.Title, "csv: fallback title is the full .csv filename");
        Eq(5, csvFile.Items.Count, "csv: sample fixture loads all material rows");
        Eq("白色混凝土", csvFile.Items[0].Name, "csv: first item name");
        Eq(4273L, csvFile.Items[0].Total, "csv: first item total");

        ParsedMaterialList csv = MaterialListParser.ParseLines(new[]
        {
            "\"Total\",\"Item\",\"Missing\",\"Available\"",
            "130,\"石头, 圆石\",130,0",
            "5,\"石头, 圆石\",5,0",
            "64,\"沙子\",64,0"
        }, "sample.csv");
        Eq("sample.csv", csv.Title, "csv: missing projection header falls back to .csv filename");
        Eq(2, csv.Items.Count, "csv: duplicate quoted names aggregate");
        Eq("石头, 圆石", csv.Items[0].Name, "csv: comma inside quoted item name is preserved");
        Eq(135L, csv.Items[0].Total, "csv: header columns are matched by name and totals aggregate");

        Throws<MaterialListParseException>(delegate
        {
            MaterialListParser.ParseLines(new[] { "just some notes", "not a material table" }, "notes");
        }, "parser: malformed text gives clear error");
    }

    private static void TestFormatting()
    {
        Eq("2x64+2", MaterialQueue.FormatStacks(130), "stacks: 130 -> 2x64+2");
        Eq("24x64+39", MaterialQueue.FormatStacks(1575), "stacks: 1575 -> 24x64+39");
        Eq("19x64+34", MaterialQueue.FormatStacks(1250), "stacks: 1250 -> 19x64+34");
        Eq("1x64+41", MaterialQueue.FormatStacks(105), "stacks: 105 -> 1x64+41");
        Eq("1x64", MaterialQueue.FormatStacks(64), "stacks: exact stack omits +0");
        Eq("2x64", MaterialQueue.FormatStacks(128), "stacks: multiple exact stacks");
        Eq("63", MaterialQueue.FormatStacks(63), "stacks: below one stack");
        Eq("4", MaterialQueue.FormatStacks(4), "stacks: single digits");
        Eq("0", MaterialQueue.FormatStacks(0), "stacks: zero");
    }

    private static void TestHotkeyConfig()
    {
        Eq("`", HotkeyConfig.Format(0, HotkeyConfig.DefaultVirtualKey),
            "hotkey: default shortcut is the backtick key");
        Eq("Ctrl+M", HotkeyConfig.Format(HotkeyConfig.ControlModifier, 0x4D),
            "hotkey: Ctrl+M is formatted with a plus separator");
        Eq("Ctrl+Alt+Shift+F1",
            HotkeyConfig.Format(HotkeyConfig.ControlModifier | HotkeyConfig.AltModifier | HotkeyConfig.ShiftModifier, 0x70),
            "hotkey: multiple modifiers keep a stable Ctrl/Alt/Shift order");
        Eq("Shift+`", HotkeyConfig.Format(HotkeyConfig.ShiftModifier, 0xC0),
            "hotkey: punctuation keys can be combined with modifiers");
        Eq("1", HotkeyConfig.GetKeyName(0x31), "hotkey: digit keys use their plain number");
        Eq(0x0007u, HotkeyConfig.NormalizeModifiers(-1),
            "hotkey: unsupported modifier bits are stripped");
        Eq(HotkeyConfig.DefaultVirtualKey, HotkeyConfig.NormalizeVirtualKey(0),
            "hotkey: missing virtual key falls back to backtick");
        Eq(0x4D, HotkeyConfig.NormalizeVirtualKey(0x4D),
            "hotkey: a saved virtual key is preserved");
        Eq("↑", HotkeyConfig.FormatListShortcut(0, HotkeyConfig.DefaultListUpKey),
            "hotkey: list Up shortcut is displayed as an up arrow");
        Eq("Ctrl+→", HotkeyConfig.FormatListShortcut(HotkeyConfig.ControlModifier, HotkeyConfig.DefaultListCheckKey),
            "hotkey: list shortcuts can combine modifiers with arrow glyphs");
        Eq("Alt+W", HotkeyConfig.FormatListShortcut(HotkeyConfig.AltModifier, 0x57),
            "hotkey: non-arrow list shortcuts use the normal key name");
        Eq(HotkeyConfig.DefaultListDownKey,
            HotkeyConfig.NormalizeListVirtualKey(0, HotkeyConfig.DefaultListDownKey),
            "hotkey: missing list virtual key falls back to its default");
    }

    private static ParsedMaterialList FourItems()
    {
        ParsedMaterialList parsed = new ParsedMaterialList();
        parsed.Title = "Queue test";
        parsed.Items.Add(new MaterialItem("A", 130));
        parsed.Items.Add(new MaterialItem("B", 64));
        parsed.Items.Add(new MaterialItem("C", 4));
        parsed.Items.Add(new MaterialItem("D", 1));
        return parsed;
    }

    private static string Names(IEnumerable<MaterialRow> rows)
    {
        return string.Join(",", rows.Select(x => x.Name + (x.IsChecked ? "*" : "")).ToArray());
    }

    private static void TestQueue()
    {
        ParsedMaterialList parsed = FourItems();
        ObservableCollection<MaterialRow> rows = MaterialQueue.BuildRows(parsed, null);
        Eq("A,B,C,D", Names(rows), "queue: initial order follows TXT");
        Check(MaterialQueue.MatchesSourceOrder(rows, parsed), "queue: fresh list matches source");

        MaterialRow a = rows[0];
        MaterialQueue.ToggleAndMoveToEnd(rows, a);
        Eq("B,C,D,A*", Names(rows), "queue: checking A moves it to absolute tail");
        Eq(4, rows.Count, "queue: count preserved after check");
        Check(!MaterialQueue.MatchesSourceOrder(rows, parsed), "queue: reordered list differs from source");

        MaterialRow c = rows.Single(x => x.Name == "C");
        MaterialQueue.ToggleAndMoveToEnd(rows, c);
        Eq("B,D,A*,C*", Names(rows), "queue: checking C appends behind already checked rows");

        MaterialQueue.ToggleAndMoveToEnd(rows, a);
        Eq("B,D,C*,A", Names(rows), "queue: unchecking A moves it to tail and clears its tick");

        MaterialQueue.ToggleAndMoveToEnd(rows, a);
        Eq("B,D,C*,A*", Names(rows), "queue: row can re-enter the tail again");

        MaterialQueue.ToggleAndMoveToEnd(rows, rows[rows.Count - 1]);
        Eq("B,D,C*,A", Names(rows), "queue: toggling the tail element keeps it at the tail");
        Eq(4, rows.Select(x => x.Name).Distinct().Count(), "queue: no element lost or duplicated");

        ObservableCollection<MaterialRow> fresh = MaterialQueue.BuildFreshRows(parsed);
        Eq("A,B,C,D", Names(fresh), "queue: fresh rebuild restores original order and clears ticks");
    }

    private static void TestRestoreAndMerge()
    {
        ParsedMaterialList before = new ParsedMaterialList();
        before.Items.Add(new MaterialItem("A", 10));
        before.Items.Add(new MaterialItem("B", 20));
        before.Items.Add(new MaterialItem("C", 30));
        before.Items.Add(new MaterialItem("D", 40));

        FileProgress saved = new FileProgress();
        saved.Queue = new List<string> { "D", "B", "A", "C", "removed" };
        saved.Checked = new List<string> { "B" };
        saved.Ignored = new List<string> { "C", "missing" };

        ParsedMaterialList after = new ParsedMaterialList();
        after.Items.Add(new MaterialItem("A", 11));
        after.Items.Add(new MaterialItem("B", 22));
        after.Items.Add(new MaterialItem("C", 33));
        after.Items.Add(new MaterialItem("E", 130));
        after.Items.Add(new MaterialItem("D", 44));
        after.Items.Add(new MaterialItem("F", 1));

        ObservableCollection<MaterialRow> ignoredRows;
        ObservableCollection<MaterialRow> rows = MaterialQueue.BuildQueues(after, saved, out ignoredRows);
        Eq("D,B*,A,E,F", Names(rows), "restore: saved order kept, removed dropped, new items appended");
        Eq(22L, rows.Single(x => x.Name == "B").Total, "restore: quantity refreshed from newly parsed TXT");
        Eq(44L, rows.Single(x => x.Name == "D").Total, "restore: reordered item still receives current total");
        Eq("2x64+2", rows.Single(x => x.Name == "E").StackText, "restore: new row gets computed stack text");
        Eq("C", Names(ignoredRows), "restore: ignored names are excluded from active and rebuilt separately");
        Eq(33L, ignoredRows[0].Total, "restore: ignored row receives refreshed quantity");
        Check(!ignoredRows[0].IsChecked, "restore: ignored row never inherits a completed mark");
    }

    private static void TestUpdateSort()
    {
        ObservableCollection<MaterialRow> rows = new ObservableCollection<MaterialRow>
        {
            new MaterialRow("A", 130, false),
            new MaterialRow("B", 64, true),
            new MaterialRow("C", 4, false),
            new MaterialRow("D", 130, true),
            new MaterialRow("E", 100, false),
            new MaterialRow("F", 130, false)
        };
        ObservableCollection<MaterialRow> ignoredRows = new ObservableCollection<MaterialRow>
        {
            new MaterialRow("X", 100, false),
            new MaterialRow("Y", 300, false),
            new MaterialRow("Z", 100, false)
        };

        MaterialQueue.SortByTotalDescending(rows, ignoredRows);
        Eq("A,F,E,C,D*,B*", Names(rows),
            "sort: active rows descend by total, equal totals stay stable, checked rows stay at tail");
        Eq("Y,X,Z", Names(ignoredRows),
            "sort: ignored rows descend by total and equal totals keep their order");
        Check(rows.Count == 6 && rows.Select(x => x.Name).Distinct().Count() == 6,
            "sort: active sort neither loses nor duplicates rows");
        Check(ignoredRows.Count == 3 && ignoredRows.Select(x => x.Name).Distinct().Count() == 3,
            "sort: ignored sort neither loses nor duplicates rows");

        // Sorting is idempotent and keeps the existing instances and checked flags.
        MaterialRow firstActive = rows[0];
        MaterialQueue.SortByTotalDescending(rows, ignoredRows);
        Eq("A,F,E,C,D*,B*", Names(rows), "sort: applying update sort again is stable");
        Check(ReferenceEquals(firstActive, rows[0]), "sort: row objects are preserved for UI state");
    }

    private static void TestIgnoreWorkflow()
    {
        ParsedMaterialList parsed = FourItems();
        ObservableCollection<MaterialRow> ignoredRows;
        ObservableCollection<MaterialRow> rows = MaterialQueue.BuildQueues(parsed, null, out ignoredRows);
        MaterialRow a = rows[0];
        MaterialRow b = rows[1];
        MaterialRow c = rows[2];
        MaterialRow d = rows[3];

        MaterialQueue.ToggleAndMoveToEnd(rows, a);
        Eq("B,C,D,A*", Names(rows), "ignore: setup checks A at the tail");
        Check(MaterialQueue.IgnoreRow(rows, ignoredRows, d), "ignore: active row can be ignored");
        Eq("B,C,A*", Names(rows), "ignore: ignored row leaves the active queue");
        Eq("D", Names(ignoredRows), "ignore: ignored row is appended to ignored queue");

        Check(MaterialQueue.IgnoreRow(rows, ignoredRows, a), "ignore: a checked row can also be ignored");
        Check(!a.IsChecked, "ignore: ignoring a checked row clears its completed mark");
        Eq("D,A", Names(ignoredRows), "ignore: later ignored row goes to ignored tail");
        Eq("B,C", Names(rows), "ignore: remaining active rows keep their order");

        Check(MaterialQueue.RestoreIgnoredRow(ignoredRows, rows, d, true),
            "ignore: circle action restores an ignored row");
        Eq("B,C,D*", Names(rows), "ignore: checked return appends behind existing checked rows");
        Eq("A", Names(ignoredRows), "ignore: checked row leaves the ignored queue");

        Check(MaterialQueue.RestoreIgnoredRow(ignoredRows, rows, a, false),
            "ignore: cancel-ignore action restores an ignored row");
        Eq("B,C,D*,A", Names(rows), "ignore: cancel-ignore appends behind the absolute tail without a tick");
        Eq(0, ignoredRows.Count, "ignore: ignored queue empties after both restore paths");
        Eq(4, rows.Select(x => x.Name).Distinct().Count(), "ignore: all four elements remain unique");

        ObservableCollection<MaterialRow> ignoredAgain;
        ObservableCollection<MaterialRow> fresh = MaterialQueue.BuildQueues(parsed, null, out ignoredAgain);
        Check(MaterialQueue.MatchesSourceState(fresh, ignoredAgain, parsed), "ignore: fresh state matches source");
        MaterialQueue.IgnoreRow(fresh, ignoredAgain, fresh[1]);
        Check(!MaterialQueue.MatchesSourceState(fresh, ignoredAgain, parsed),
            "ignore: state with any ignored item differs from source");
    }

    private static void TestPersistence()
    {
        string scratch = Path.Combine(Path.GetTempPath(), "MaterialScreen-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(scratch);
            StateStore store = new StateStore(scratch);
            AppState state = new AppState();
            state.LastFolder = @"C:\Minecraft\config\litematica";
            state.LastFile = state.LastFolder + @"\material_list_test.txt";
            state.Topmost = true;
            state.ShortcutCreated = true;
            state.WindowLeft = 120.5;
            state.WindowTop = 64;
            state.WindowWidth = 620;
            state.WindowHeight = 840;
            state.PinHotkeyModifiers = (int)HotkeyConfig.ControlModifier;
            state.PinHotkeyKey = 0x4D;
            state.ListUpModifiers = (int)HotkeyConfig.ShiftModifier;
            state.ListUpKey = 0x57;
            state.ListDownModifiers = (int)HotkeyConfig.AltModifier;
            state.ListDownKey = 0x53;
            state.ListCheckKey = 0x44;
            state.ListIgnoreKey = 0x41;
            FileProgress progress = new FileProgress();
            progress.Queue = new List<string> { "脚手架", "平滑石头台阶" };
            progress.Checked = new List<string> { "平滑石头台阶" };
            progress.Ignored = new List<string> { "铁轨", "漏斗" };
            state.Files[StateStore.PathKey(state.LastFile)] = progress;

            store.Save(state);
            Check(File.Exists(store.StateFilePath), "state: file written");
            Check(!File.Exists(store.StateFilePath + ".tmp"), "state: temp file cleaned up atomically");

            AppState loaded = new StateStore(scratch).Load();
            Eq(state.LastFolder, loaded.LastFolder, "state: last folder round-trips");
            Eq(state.LastFile, loaded.LastFile, "state: last file round-trips");
            Check(!loaded.Topmost, "state: always-on-top is runtime-only and never persisted");
            Check(loaded.ShortcutCreated, "state: first-run shortcut flag round-trips");
            Check(loaded.WindowLeft.HasValue && loaded.WindowLeft.Value == 120.5 &&
                  loaded.WindowTop.HasValue && loaded.WindowTop.Value == 64 &&
                  loaded.WindowWidth.HasValue && loaded.WindowWidth.Value == 620 &&
                  loaded.WindowHeight.HasValue && loaded.WindowHeight.Value == 840,
                "state: saved window position and size round-trip");
            Eq(0x4D, loaded.PinHotkeyKey, "state: custom pin hotkey round-trips");
            Eq((int)HotkeyConfig.ControlModifier, loaded.PinHotkeyModifiers,
                "state: custom pin hotkey modifiers round-trip");
            Check(loaded.ListUpModifiers == (int)HotkeyConfig.ShiftModifier && loaded.ListUpKey == 0x57 &&
                  loaded.ListDownModifiers == (int)HotkeyConfig.AltModifier && loaded.ListDownKey == 0x53 &&
                  loaded.ListCheckModifiers == 0 && loaded.ListCheckKey == 0x44 &&
                  loaded.ListIgnoreModifiers == 0 && loaded.ListIgnoreKey == 0x41,
                "state: custom list shortcuts round-trip");
            FileProgress restored = loaded.Files[StateStore.PathKey(state.LastFile)];
            Check(restored != null, "state: progress entry found case-insensitively");
            Eq("脚手架,平滑石头台阶", string.Join(",", restored.Queue.ToArray()), "state: queue order round-trips");
            Eq("平滑石头台阶", string.Join(",", restored.Checked.ToArray()), "state: checked flags round-trip");
            Eq("铁轨,漏斗", string.Join(",", restored.Ignored.ToArray()), "state: ignored queue round-trips");
            Eq(2, loaded.Version, "state: new saves use schema version 2");

            // A real v0.1 document has no Ignored property. It must still restore cleanly.
            File.WriteAllText(store.StateFilePath,
                "{\"Version\":1,\"Files\":{\"c:\\\\x\\\\a.txt\":{\"Queue\":[\"B\",\"A\"],\"Checked\":[\"B\"]}}}",
                Encoding.UTF8);
            AppState legacy = new StateStore(scratch).Load();
            FileProgress legacyProgress = legacy.Files["c:\\x\\a.txt"];
            Check(legacyProgress != null && legacyProgress.Ignored != null && legacyProgress.Ignored.Count == 0,
                "state: v0.1 progress without Ignored upgrades safely");
            Eq("B,A", string.Join(",", legacyProgress.Queue.ToArray()), "state: legacy queue preserved");
            Eq(2, legacy.Version, "state: legacy state upgraded in memory");
            Check(!legacy.ShortcutCreated, "state: legacy state still needs its first shortcut");
            Check(!legacy.WindowLeft.HasValue && !legacy.WindowTop.HasValue &&
                  !legacy.WindowWidth.HasValue && !legacy.WindowHeight.HasValue,
                "state: legacy state has no saved window placement");
            Eq(HotkeyConfig.DefaultVirtualKey, legacy.PinHotkeyKey,
                "state: legacy state defaults to the backtick pin hotkey");
            Eq(0, legacy.PinHotkeyModifiers, "state: legacy pin hotkey has no modifiers");
            Check(legacy.ListUpKey == HotkeyConfig.DefaultListUpKey &&
                  legacy.ListDownKey == HotkeyConfig.DefaultListDownKey &&
                  legacy.ListCheckKey == HotkeyConfig.DefaultListCheckKey &&
                  legacy.ListIgnoreKey == HotkeyConfig.DefaultListIgnoreKey &&
                  legacy.ListUpModifiers == 0 && legacy.ListDownModifiers == 0 &&
                  legacy.ListCheckModifiers == 0 && legacy.ListIgnoreModifiers == 0,
                "state: legacy state defaults list shortcuts to the four arrow keys");

            File.WriteAllText(store.StateFilePath, "{ this is not json", Encoding.UTF8);
            AppState bad = new StateStore(scratch).Load();
            Check(bad != null && bad.Files != null && bad.Files.Count == 0, "state: corrupt file falls back safely");
        }
        finally
        {
            if (Directory.Exists(scratch))
            {
                Directory.Delete(scratch, true);
            }
        }
    }

    private static void TestWindowPlacement()
    {
        double left;
        double top;
        double width;
        double height;
        Check(WindowPlacementPolicy.TryRestore(
            120, 80, 620, 840, 510, 813, 480, 660, 0, 0, 1920, 1080,
            out left, out top, out width, out height) &&
            left == 120 && top == 80 && width == 620 && height == 840,
            "placement: an on-screen saved position and size are restored");
        Check(WindowPlacementPolicy.TryRestore(
            1960, 100, 510, 813, 510, 813, 480, 660, 0, 0, 3840, 1080,
            out left, out top, out width, out height) &&
            left == 1960,
            "placement: a position on a second monitor is kept");
        Check(WindowPlacementPolicy.TryRestore(
            -50, -900, 510, 813, 510, 813, 480, 660, -1920, -1080, 3840, 2160,
            out left, out top, out width, out height) &&
            left == -50 && top == -900,
            "placement: a position on a monitor left of or above the primary is kept");
        Check(!WindowPlacementPolicy.TryRestore(
            null, null, null, null, 510, 813, 480, 660, 0, 0, 1920, 1080,
            out left, out top, out width, out height),
            "placement: a fresh or legacy state keeps the default centered window");
        Check(!WindowPlacementPolicy.TryRestore(
            3000, 100, 510, 813, 510, 813, 480, 660, 0, 0, 1920, 1080,
            out left, out top, out width, out height),
            "placement: a position on a disconnected monitor falls back to the default");
        Check(!WindowPlacementPolicy.TryRestore(
            100, -700, 510, 813, 510, 813, 480, 660, 0, 0, 1920, 1080,
            out left, out top, out width, out height),
            "placement: a position whose title bar is off-screen falls back to the default");
        Check(WindowPlacementPolicy.TryRestore(
            100, 100, 100, 5000, 510, 813, 480, 660, 0, 0, 1920, 1080,
            out left, out top, out width, out height) &&
            width == 480 && height == 1080,
            "placement: restored size respects the minimum and current virtual screen size");
        Check(WindowPlacementPolicy.TryRestore(
            100, 100, double.NaN, 0, 510, 813, 480, 660, 0, 0, 1920, 1080,
            out left, out top, out width, out height) &&
            width == 510 && height == 813,
            "placement: a saved position without a usable size uses the default size");
    }

    private static void TestScanner()
    {
        string scratch = Path.Combine(Path.GetTempPath(), "MaterialScreen-scan-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(scratch);
            string newest = Path.Combine(scratch, "newest.TXT");
            string middle = Path.Combine(scratch, "middle.CSV");
            string older = Path.Combine(scratch, "older.txt");
            File.WriteAllText(newest, "newest", Encoding.UTF8);
            File.WriteAllText(middle, "middle", Encoding.UTF8);
            File.WriteAllText(older, "older", Encoding.UTF8);
            File.WriteAllText(Path.Combine(scratch, "ignore.txtx"), "nope", Encoding.UTF8);
            File.WriteAllText(Path.Combine(scratch, "ignore.csvx"), "nope", Encoding.UTF8);
            File.WriteAllText(Path.Combine(scratch, "ignore.json"), "{}", Encoding.UTF8);
            string nested = Path.Combine(scratch, "nested");
            Directory.CreateDirectory(nested);
            File.WriteAllText(Path.Combine(nested, "deep.txt"), "nope", Encoding.UTF8);
            File.SetLastWriteTimeUtc(newest, new DateTime(2026, 1, 3, 0, 0, 0, DateTimeKind.Utc));
            File.SetLastWriteTimeUtc(middle, new DateTime(2026, 1, 2, 12, 0, 0, DateTimeKind.Utc));
            File.SetLastWriteTimeUtc(older, new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));

            List<MaterialFileEntry> files = MaterialFileScanner.FindMaterialFiles(scratch);
            Eq(3, files.Count, "scanner: top-level .txt and .csv material lists are returned");
            Eq("newest.TXT", files[0].Name, "scanner: newest modified first");
            Eq("middle.CSV", files[1].Name, "scanner: csv export participates in modified-date ordering");
            Eq("older.txt", files[2].Name, "scanner: oldest file follows by modified date");
            Throws<DirectoryNotFoundException>(delegate
            {
                MaterialFileScanner.FindMaterialFiles(Path.Combine(scratch, "missing"));
            }, "scanner: missing folder gives friendly error type");
        }
        finally
        {
            if (Directory.Exists(scratch))
            {
                Directory.Delete(scratch, true);
            }
        }
    }

    private static string ReadShortcutTarget(string shortcutPath)
    {
        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null)
        {
            return null;
        }

        object shell = Activator.CreateInstance(shellType);
        object shortcut = null;
        try
        {
            shortcut = shellType.InvokeMember(
                "CreateShortcut",
                BindingFlags.InvokeMethod,
                null,
                shell,
                new object[] { shortcutPath });
            return shortcut.GetType().InvokeMember(
                "TargetPath",
                BindingFlags.GetProperty,
                null,
                shortcut,
                null) as string;
        }
        finally
        {
            if (shortcut != null && Marshal.IsComObject(shortcut))
            {
                Marshal.FinalReleaseComObject(shortcut);
            }

            if (shell != null && Marshal.IsComObject(shell))
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }
    }

    private static void TestDesktopShortcut()
    {
        string scratch = Path.Combine(Path.GetTempPath(), "MaterialScreen-shortcut-" + Guid.NewGuid().ToString("N"));
        try
        {
            string desktop = Path.Combine(scratch, "Desktop");
            Directory.CreateDirectory(desktop);
            string target = Path.Combine(scratch, "材料小屏.exe");
            File.WriteAllBytes(target, new byte[] { 0x4D, 0x5A });
            string shortcutPath = Path.Combine(desktop, DesktopShortcut.DefaultShortcutFileName);
            string error;

            bool created = DesktopShortcut.EnsureExists(
                shortcutPath,
                target,
                DesktopShortcut.DefaultDescription,
                out error);
            Check(created && File.Exists(shortcutPath) && string.IsNullOrEmpty(error),
                "shortcut: first run creates a .lnk shortcut in the supplied desktop folder");
            string resolved = ReadShortcutTarget(shortcutPath);
            Check(!string.IsNullOrEmpty(resolved) &&
                  string.Equals(Path.GetFullPath(resolved), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase),
                "shortcut: the .lnk target points to the current executable");

            string anotherTarget = Path.Combine(scratch, "另一个程序.exe");
            File.WriteAllBytes(anotherTarget, new byte[] { 0x4D, 0x5A });
            bool ensuredAgain = DesktopShortcut.EnsureExists(
                shortcutPath,
                anotherTarget,
                "另一个说明",
                out error);
            Check(ensuredAgain &&
                  string.Equals(Path.GetFullPath(ReadShortcutTarget(shortcutPath)), Path.GetFullPath(target),
                      StringComparison.OrdinalIgnoreCase),
                "shortcut: an existing shortcut is left untouched on later launches");
        }
        finally
        {
            if (Directory.Exists(scratch))
            {
                Directory.Delete(scratch, true);
            }
        }
    }

    private static byte[] MakePngBytes(Color color, int width, int height)
    {
        using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb))
        using (Graphics graphics = Graphics.FromImage(bitmap))
        using (MemoryStream stream = new MemoryStream())
        {
            graphics.Clear(color);
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }
    }

    private static void AddZipFile(ZipArchive archive, string name, byte[] bytes)
    {
        ZipArchiveEntry entry = archive.CreateEntry(name);
        using (Stream stream = entry.Open())
        {
            stream.Write(bytes, 0, bytes.Length);
        }
    }

    private static void TestMinecraftTextures()
    {
        string scratch = Path.Combine(Path.GetTempPath(), "MaterialScreen-texture-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(scratch);
            string assets = Path.Combine(scratch, "assets");
            Directory.CreateDirectory(Path.Combine(assets, "indexes"));
            string jarPath = Path.Combine(scratch, "test-version.jar");
            File.WriteAllText(Path.Combine(scratch, "test-version.json"),
                "{\"assetIndex\":{\"id\":\"17\"}}", new UTF8Encoding(false));

            string languageJson = "{\"item.minecraft.test_sword\":\"测试剑\",\"block.minecraft.test_block\":\"测试方块\",\"block.minecraft.test_chest\":\"测试箱子\"}";
            string languageHash;
            using (SHA1 sha = SHA1.Create())
            {
                languageHash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(languageJson)))
                    .Replace("-", string.Empty).ToLowerInvariant();
            }

            string objectDirectory = Path.Combine(assets, "objects", languageHash.Substring(0, 2));
            Directory.CreateDirectory(objectDirectory);
            File.WriteAllText(Path.Combine(objectDirectory, languageHash.Substring(2)), languageJson,
                new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(assets, "indexes", "17.json"),
                "{\"objects\":{\"minecraft/lang/zh_cn.json\":{\"hash\":\"" + languageHash + "\"}}}",
                new UTF8Encoding(false));

            byte[] blockTexture = MakePngBytes(Color.FromArgb(180, 60, 40), 16, 16);
            byte[] swordTexture = MakePngBytes(Color.FromArgb(40, 120, 200), 16, 16);
            byte[] chestTexture = MakePngBytes(Color.FromArgb(120, 150, 60), 64, 64);
            using (FileStream stream = File.Create(jarPath))
            using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                AddZipFile(archive, "assets/minecraft/items/test_block.json", Encoding.UTF8.GetBytes(
                    "{\"model\":{\"type\":\"minecraft:model\",\"model\":\"minecraft:block/test_block\"}}"));
                AddZipFile(archive, "assets/minecraft/models/block/test_block.json", Encoding.UTF8.GetBytes(
                    "{\"parent\":\"minecraft:block/cube_all\",\"textures\":{\"all\":\"minecraft:block/test_texture\"}}"));
                AddZipFile(archive, "assets/minecraft/textures/block/test_texture.png", blockTexture);

                AddZipFile(archive, "assets/minecraft/items/test_sword.json", Encoding.UTF8.GetBytes(
                    "{\"model\":{\"type\":\"minecraft:model\",\"model\":\"minecraft:item/test_sword\"}}"));
                AddZipFile(archive, "assets/minecraft/models/item/test_sword.json", Encoding.UTF8.GetBytes(
                    "{\"parent\":\"minecraft:item/generated\",\"textures\":{\"layer0\":\"minecraft:item/test_sword_texture\"}}"));
                AddZipFile(archive, "assets/minecraft/textures/item/test_sword_texture.png", swordTexture);

                AddZipFile(archive, "assets/minecraft/items/test_chest.json", Encoding.UTF8.GetBytes(
                    "{\"model\":{\"type\":\"minecraft:select\",\"fallback\":{\"type\":\"minecraft:special\",\"base\":\"minecraft:item/test_chest\",\"model\":{\"type\":\"minecraft:chest\",\"texture\":\"minecraft:normal\"}}}}"));
                AddZipFile(archive, "assets/minecraft/models/item/test_chest.json", Encoding.UTF8.GetBytes(
                    "{\"textures\":{\"particle\":\"minecraft:block/test_texture\"}}"));
                AddZipFile(archive, "assets/minecraft/textures/entity/chest/normal.png", chestTexture);
            }

            MinecraftTextureProvider provider = MinecraftTextureProvider.CreateForPaths(
                jarPath, assets, Path.Combine(scratch, "cache"));
            string blockUri = provider.GetIconUri("测试方块");
            string swordUri = provider.GetIconUri("测试剑");
            string chestUri = provider.GetIconUri("测试箱子");
            string placeholderUri = provider.GetIconUri("不存在的测试物品");
            Check(File.ReadAllBytes(new Uri(blockUri).LocalPath).SequenceEqual(blockTexture),
                "texture: block name resolves to its Minecraft block texture");
            Check(File.ReadAllBytes(new Uri(swordUri).LocalPath).SequenceEqual(swordTexture),
                "texture: item name resolves through the generated item model");
            bool cachedSame = provider.GetIconUri("测试方块") == blockUri;
            using (Image chestImage = Image.FromFile(new Uri(chestUri).LocalPath))
            {
                Check(cachedSame && chestImage.Width == 16 && chestImage.Height == 16,
                    "texture: special chest model is cropped to a square icon and cached");
            }
            Check(File.Exists(new Uri(placeholderUri).LocalPath) && placeholderUri != blockUri,
                "texture: unknown names get a local placeholder image");
        }
        finally
        {
            if (Directory.Exists(scratch))
            {
                Directory.Delete(scratch, true);
            }
        }
    }
}
