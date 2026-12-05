using System.Text.Json;
using System.Windows;
using ClaimCRAFTs;
using ClaimCRAFTs.Models;
using ClaimCRAFTs.Services;

var failures = new List<string>();
void Check(bool value, string name)
{
    if (!value) failures.Add(name);
}

// v0.4.1: local, case-insensitive partial matching and workspace geometry.
Check(CraftSearch.Matches("mini", "Luminite Ore", "Someone"), "Quick-Search matches interior item substring");
Check(CraftSearch.Matches("  FERT ", "Fine Fertilizer", "Someone"), "Quick-Search trims and ignores case");
Check(CraftSearch.Matches("haz", "Fine Plank", "Hazard"), "Quick-Search matches character names");
Check(CraftSearch.Matches("", null, null) && !CraftSearch.Matches("absent", "Plank", "Hazard"),
    "Empty query restores all rows and nonmatches are excluded");
var workArea = new Rect(-1920, 0, 1920, 1040);
var currentMain = new Rect(-1800, 50, 435, 690);
Check(PassiveWindow.TryWorkspaceLayout(workArea, currentMain, 350, 365, 320, 330,
        PassiveWindow.DockSide.Right, out var workspaceMain, out var workspacePassive, out var workspaceSide)
      && workspaceMain == new Rect(-1920, 0, 435, 1040)
      && workspacePassive == new Rect(-1485, 0, 1485, 1040)
      && workspaceSide == PassiveWindow.DockSide.Right,
    "Fill Workspace uses negative monitor origin and taskbar-safe work area");
Check(PassiveWindow.TryWorkspaceLayout(workArea, currentMain, 350, 365, 320, 330,
        PassiveWindow.DockSide.Left, out workspaceMain, out workspacePassive, out workspaceSide)
      && workspacePassive.Right == workspaceMain.Left && workspaceMain.Right == workArea.Right,
    "Fill Workspace preserves left-side docking");
Check(PassiveWindow.TryWorkspaceLayout(new Rect(0, 0, 600, 900), currentMain, 350, 365, 320, 330,
        PassiveWindow.DockSide.Right, out workspaceMain, out workspacePassive, out workspaceSide)
      && workspaceSide == PassiveWindow.DockSide.Bottom && workspaceMain.Bottom == workspacePassive.Top,
    "Narrow monitors fall back to stacked workspace");
Check(!PassiveWindow.TryWorkspaceLayout(new Rect(0, 0, 400, 500), currentMain, 350, 365, 320, 330,
        PassiveWindow.DockSide.Right, out _, out _, out _),
    "Insufficient workspace leaves normal layout intact");
Check(PassiveWindow.TryAdjacentDock(new Rect(0, 0, 1920, 1040),
        new Rect(0, 20, 435, 690), new Rect(850, 50, 615, 690), 320, 330,
        out var adjacentSide, out var adjacentBounds)
      && adjacentSide == PassiveWindow.DockSide.Right && adjacentBounds.Left == 435,
    "Locking a detached window chooses an available adjacent edge");
var dockSettings = JsonSerializer.Deserialize<UserSettings>(
    JsonSerializer.Serialize(new UserSettings { PassiveDockConfirmed = true, PassiveDockLocked = true }))!;
Check(dockSettings.PassiveDockLocked && dockSettings.PassiveDockConfirmed,
    "Explicit docking lock persists across settings serialization");

PassiveCraft Craft(string id, string name, string owner, string status, string building,
    int recipeId = 7, double? duration = 1800, DateTimeOffset? started = null) =>
    new(id, building, name, [], owner, owner, recipeId, "Smelt", "Emarium Ingot",
        8, status, started, duration, null);

var start = DateTimeOffset.Parse("2030-01-01T10:00:00+00:00");
var jobs = new[]
{
    Craft("101", "Rough Smelter", "12", "Processing", "200", started: start),
    Craft("102", "Regal Smelter", "12", "Processing", "201", started: start),
    Craft("103", "Regal Smelter", "12", "Processing", "201", started: start.AddSeconds(3)),
    Craft("104", "Rough Smelter", "12", "Complete", "200", started: start),
    Craft("105", "Regal Smelter", "12", "Complete", "201", started: start),
    Craft("106", "Rough Smelter", "12", "Queued", "200"),
    Craft("107", "Rough Smelter", "13", "Processing", "200", started: start),
    Craft("108", "Rough Smelter", "12", "Processing", "200", recipeId: 99, started: start)
};
var rows = PassivePresentation.Rows(jobs);
Check(rows.Count == 6, "Passive grouping: 6 rows");
Check(rows[0].Status == "Complete" && rows[0].Quantity == 2, "Combine complete across buildings");
Check(rows[1].Status == "Processing" && rows[1].Quantity == 2, "Combine same-time processing across tiers");
Check(rows[2].Status == "Processing" && rows[2].Quantity == 1, "Separate different processing timestamp");
Check(rows.Last().Status == "Queued", "Queued last");
Check(rows.Count(r => r.OwnerId == "13") == 1, "Separate characters");
Check(rows.Count(r => r.RecipeId == 99) == 1, "Separate different recipe with same output");
Check(PassivePresentation.Station(jobs[0]) == "Smelters", "Smelters category");
Check(PassivePresentation.Station(Craft("9", "Regal Kiln", "12", "Queued", "3")) == "Kilns", "Kilns category");
Check(PassivePresentation.Station(Craft("9", "Peach Tree", "12", "Queued", "3")) == "Peach Trees", "Peach Trees category");
Check(PassivePresentation.Station(Craft("9", "Mystery Station", "12", "Queued", "3")) == PassivePresentation.Other, "Unknown fallback");

var settings = new ClaimViewPreferences();
var ordered = PassivePresentation.StationOrder(settings);
Check(ordered.SequenceEqual(PassivePresentation.DefaultStations.Concat([PassivePresentation.Other])),
    "Default station order");
PassivePresentation.MoveBefore(settings.StationOrder, "Hutches", "Smelters", PassivePresentation.DefaultStations);
Check(PassivePresentation.StationOrder(settings)[0] == "Hutches", "Custom station reordering");
PassivePresentation.MoveBefore(settings.PlayerOrder, "13", "12", ["12", "13"]);
Check(settings.PlayerOrder.SequenceEqual(["13", "12"]), "Shared player reordering");
PassivePresentation.MoveAfter(settings.PlayerOrder, "13", "12", ["13", "12"]);
Check(settings.PlayerOrder.SequenceEqual(["12", "13"]), "Move after grid target");

// Migrating from Preview 7 keeps existing claim-level order until a station
// is explicitly rearranged. Subsequent moves only affect their own station.
var perStation = new ClaimViewPreferences { PlayerOrder = ["13", "12"] };
var testOwners = new[] { (Id: "12", Name: "Alpha"), (Id: "13", Name: "Beta") };
Check(PassivePresentation.PlayerOrder(perStation, testOwners, "Smelters")
        .SequenceEqual(["13", "12"]) &&
      PassivePresentation.PlayerOrder(perStation, testOwners, "Kilns")
        .SequenceEqual(["13", "12"]),
    "Legacy player ordering is preserved as the initial per-station order");
var kilnOrder = perStation.EditablePlayerOrderFor("Kilns");
PassivePresentation.MoveBefore(kilnOrder, "12", "13", ["12", "13"]);
Check(PassivePresentation.PlayerOrder(perStation, testOwners, "Kilns")
        .SequenceEqual(["12", "13"]) &&
      PassivePresentation.PlayerOrder(perStation, testOwners, "Smelters")
        .SequenceEqual(["13", "12"]),
    "Rearranging players in Kilns does not rearrange Smelters");
var restoredStations = JsonSerializer.Deserialize<ClaimViewPreferences>(
    JsonSerializer.Serialize(perStation))!;
Check(PassivePresentation.PlayerOrder(restoredStations, testOwners, "Kilns")
        .SequenceEqual(["12", "13"]) &&
      PassivePresentation.PlayerOrder(restoredStations, testOwners, "Smelters")
        .SequenceEqual(["13", "12"]),
    "Independent station player order survives settings serialization");

restoredStations.StationOrder.Add("Hutches");
restoredStations.CollapsedPassiveCategories.Add("Kilns");
restoredStations.FavoriteCharacterIds.Add("13");
restoredStations.Passive.NoPermissions = false;
restoredStations.ResetPassiveLayout();
Check(PassivePresentation.StationOrder(restoredStations)
        .SequenceEqual(PassivePresentation.DefaultStations.Concat([PassivePresentation.Other])) &&
      restoredStations.PlayerOrder.Count == 0 &&
      restoredStations.StationPlayerOrders.Count == 0 &&
      restoredStations.CollapsedPassiveCategories.Count == 0,
    "Reset layout restores default station and player orders and expands categories");
Check(restoredStations.FavoriteCharacterIds.SequenceEqual(["13"]) &&
      !restoredStations.Passive.NoPermissions,
    "Reset layout preserves character favorites and visibility filters");
Check(PassivePresentation.PlayerOrder(restoredStations, testOwners, "Kilns")
        .SequenceEqual(["12", "13"]),
    "Reset layout restores alphabetical character order");

Check(PassiveWindow.CardColumns(400, 0) == 1 &&
      PassiveWindow.CardColumns(480, 1) == 2,
    "Card grid uses appropriate column counts for narrow and wide layouts");
Check(PassiveWindow.CardColumns(460, 1) == 1 &&
      PassiveWindow.CardColumns(430, 2) == 2,
    "Card grid does not oscillate around the one/two-column resize threshold");
Check(PassiveWindow.CardColumns(420, 2) == 1 &&
      PassiveWindow.CardColumns(705, 2) == 3,
    "Card grid eventually follows decisive shrink/growth");

var owner = new ClaimMember("44", "Member A", true);
var claim = new ClaimDetails("55", "Test", "1",
    new Dictionary<string, ClaimMember> { ["44"] = owner, ["45"] = new ClaimMember("45", "Member B", false) });
Check(ClaimAccess.Classify(claim, "1") == OwnerKind.Member, "Claim owner classification");
Check(ClaimAccess.Classify(claim, "44") == OwnerKind.Member, "Storage member classification");
Check(ClaimAccess.Classify(claim, "45") == OwnerKind.NoPermissions, "No-perms classification");
Check(ClaimAccess.Classify(claim, "999") == OwnerKind.NonMember, "Visitor classification");
var uniqueJobs = new[]
{
    Craft("aa", "Rough Smelter", "44", "Queued", "100"),
    Craft("ab", "Regal Smelter", "44", "Processing", "200", started: start),
    Craft("ac", "Rough Smelter", "45", "Complete", "100"),
    Craft("ad", "Regal Smelter", "999", "Queued", "200"),
    Craft("ae", "Regal Smelter", "1", "Processing", "200", started: start)
};
var allPlayers = new ViewFilters();
Check(ClaimAccess.PassiveOwnerCount(claim, uniqueJobs, allPlayers, OwnerKind.Member) == 2,
    "Passive members count unique characters, not jobs");
Check(ClaimAccess.PassiveOwnerCount(claim, uniqueJobs, allPlayers, OwnerKind.NoPermissions) == 1,
    "No-perms characters count once");
Check(ClaimAccess.PassiveOwnerCount(claim, uniqueJobs, allPlayers, OwnerKind.NonMember) == 1,
    "Non-member characters count once");
allPlayers.AllPlayers = false; allPlayers.PlayerIds.Add("44");
Check(ClaimAccess.PassiveOwnerCount(claim, uniqueJobs, allPlayers, OwnerKind.Member) == 1 &&
      ClaimAccess.PassiveOwnerCount(claim, uniqueJobs, allPlayers, OwnerKind.NonMember) == 0,
    "Passive membership badges respect character selection");

var filter = new ViewFilters();
Check(filter.Includes("44", OwnerKind.Member), "Default show all");
filter.NonMembers = false;
Check(!filter.Includes("999", OwnerKind.NonMember), "Hide visitor");
filter.AllPlayers = false; filter.PlayerIds.Add("44");
Check(filter.Includes("44", OwnerKind.Member) && !filter.Includes("1", OwnerKind.Member), "Multi-character selection");
filter.PlayerIds.Add("1");
Check(filter.Includes("1", OwnerKind.Member), "Select multiple characters");
var selection = new ViewFilters();
selection.ToggleCharacter("44");
Check(!selection.AllPlayers && selection.PlayerIds.SequenceEqual(["44"]),
    "Selecting the first character exits Show All");
selection.ToggleCharacter("1");
selection.ToggleCharacter("44");
Check(!selection.AllPlayers && selection.PlayerIds.SequenceEqual(["1"]),
    "Unticking one of several characters keeps the remaining selection");
selection.ToggleCharacter("1");
Check(selection.AllPlayers && selection.PlayerIds.Count == 0,
    "Unticking the last character automatically restores Show All");

// The live dragged WPF element remains within the clipped overlay, without
// using an adorner or the operating system's drag/drop surface.
Check(PassiveWindow.PreviewScale(new Size(400, 200), new Size(600, 400)) == 1,
    "Small dragged cards retain their original size");
Check(Math.Abs(PassiveWindow.PreviewScale(new Size(500, 1000), new Size(360, 500)) -
               492d / 1000d) < .001,
    "Tall dragged stations fit completely within the available viewport");
var dragPosition = PassiveWindow.ConfinePreview(
    new Point(170, 140), new Point(25, 20),
    new Size(120, 100), new Size(360, 280));
Check(dragPosition == new Point(145, 120),
    "Preview follows pointer while preserving where the grip was picked up");
dragPosition = PassiveWindow.ConfinePreview(
    new Point(800, 700), new Point(25, 20),
    new Size(120, 100), new Size(360, 280));
Check(dragPosition == new Point(240, 180),
    "Dragged boxes remain within the passive viewport even at the edges");

var snapBox = new Rect(100, 100, 150, 100);
Check(PassiveWindow.DistanceToBox(snapBox, new Point(125, 125)) == 0,
    "Dragging inside an available box is a valid drop target");
Check(Math.Abs(PassiveWindow.DistanceToBox(snapBox, new Point(260, 210)) -
               Math.Sqrt(200)) < 0.001,
    "Box drag snapping uses distance to the nearest actual edge");
Check(PassiveWindow.DistanceToBox(snapBox, new Point(500, 300)) >
      PassiveWindow.BoxSnapDistance,
    "Far-away player or station boxes do not attract a drag");
Check(PassiveWindow.CursorTravel(new Point(120, 80), new Point(127, 86)) <
      PassiveWindow.ReorderHysteresis,
    "Small cursor movements cannot flip the accepted drop slot repeatedly");
Check(PassiveWindow.CursorTravel(new Point(120, 80), new Point(160, 80)) >
      PassiveWindow.ReorderHysteresis,
    "Deliberate movement can shift to a different snap slot");

var mainBounds = new Rect(100, 100, 400, 400);
Check(PassiveWindow.NearestDockSide(mainBounds,
    new Rect(508, 120, 350, 330), 30) == PassiveWindow.DockSide.Right,
    "Magnetic docking snaps beside the right edge");
Check(PassiveWindow.NearestDockSide(mainBounds,
    new Rect(-260, 120, 350, 330), 30) == PassiveWindow.DockSide.Left,
    "Magnetic docking snaps beside the left edge");
Check(PassiveWindow.NearestDockSide(mainBounds,
    new Rect(120, -238, 350, 330), 30) == PassiveWindow.DockSide.Top,
    "Magnetic docking snaps above the window");
Check(PassiveWindow.NearestDockSide(mainBounds,
    new Rect(120, 509, 350, 330), 30) == PassiveWindow.DockSide.Bottom,
    "Magnetic docking snaps below the window");
Check(PassiveWindow.NearestDockSide(mainBounds,
    new Rect(507, 800, 350, 330), 30) == PassiveWindow.DockSide.None,
    "No magnet when windows have no perpendicular overlap");
Check(PassiveWindow.NearestDockSide(mainBounds,
    new Rect(560, 110, 350, 330), 30) == PassiveWindow.DockSide.None,
    "Magnet releases when moved beyond the snap distance");

var user = new UserSettings();
user.PassiveWindowLeft = 122;
user.PassiveWindowTop = 321;
user.PassiveWindowWidth = 650;
user.PassiveWindowHeight = 550;
user.PassiveDockSide = "Bottom";
user.PassiveDockConfirmed = true;
user.ForClaim("55").FavoriteCharacterIds.Add("44");
var savedSettings = JsonSerializer.Deserialize<UserSettings>(JsonSerializer.Serialize(user))!;
Check(savedSettings.PassiveWindowLeft == 122 &&
      savedSettings.PassiveWindowTop == 321 &&
      savedSettings.PassiveWindowWidth == 650 &&
      savedSettings.PassiveWindowHeight == 550 &&
      savedSettings.PassiveDockSide == "Bottom" &&
      savedSettings.PassiveDockConfirmed,
    "Passive geometry and docking survive settings serialization");
Check(savedSettings.ForClaim("55").FavoriteCharacterIds.SequenceEqual(["44"]),
    "Per-claim character favorites survive settings serialization");
Check(!new UserSettings { PassiveDockSide = "Right" }.PassiveDockConfirmed,
    "Legacy inferred docking state does not silently attach windows");
user.ForClaim("55").Main.AllPlayers = false;
Check(user.ForClaim("66").Main.AllPlayers && user.ForClaim("55").Passive.AllPlayers,
    "Independent per-claim and per-window filters");

const string json = """
[
  {"id":"9007199254740993","kind":"Passive","status":"Processing","building_id":"101",
   "building_name":"Regal Smelter","owner_id":"9007199254740995",
   "owner_name":"Bris","recipe_id":300,"recipe_name":"Smelt ingot",
   "outputs":[{"name":"Emarium Ingot","tier":8}],
   "timestamp":"2030-01-01T10:00:00Z","duration_seconds":3600,"slot":5},
  {"id":"10","kind":"Passive","status":"Queued","building_id":"101",
   "building_name":"Regal Smelter","owner_id":"9007199254740995",
   "recipe_id":300,"outputs":[],"timestamp":"2030-01-01T09:00:00Z"},
  {"id":"11","kind":"Passive","status":"Complete","building_id":"101",
   "building_name":"Regal Smelter","owner_id":"9007199254740995","recipe_id":300,
   "outputs":[],"timestamp":"2030-01-01T07:00:00Z"},
  {"id":"12","kind":"Active","status":"Active","building_id":"101","owner_id":"1","public":true}
]
""";
using var doc = JsonDocument.Parse(json);
var passives = ApiClient.ParsePassives(doc.RootElement);
Check(passives.Count == 3, "Passive parser excludes active jobs");
Check(passives[0].Id == "9007199254740993" &&
    passives[0].OwnerId == "9007199254740995", "Preserve 64-bit IDs");
Check(passives[0].FinishesAt == start.AddHours(1), "Finish time from timestamp and duration");
Check(passives[0].Slot == 5 && passives[0].OutputTier == 8, "Parse slot and tier");
Check(passives[1].FinishesAt is null, "Queued has no calculated start or finish");
Check(passives[2].FinishesAt is null, "Complete doesn't get a future countdown");
Check(ApiClient.ParseCrafts(doc.RootElement).Count == 1, "Active parser unchanged");

// Compact passive cards: logical rows, whole-line resizing and scoped persistence.
Check(PassiveCardSizing.VisibleRows(1, 5) == 1 &&
      PassiveCardSizing.VisibleRows(4, 5) == 4 &&
      PassiveCardSizing.VisibleRows(17, 5) == 5,
    "Default card height fits small cards and caps long cards at five rows");
Check(PassiveCardSizing.VisibleRows(3, 10) == 3 &&
      PassiveCardSizing.VisibleRows(17, 10) == 10,
    "Card preference survives temporary reductions in available rows");
Check(PassiveCardSizing.SnapRows(5, 8, 17) == 5 &&
      PassiveCardSizing.SnapRows(5, 18, 17) == 6 &&
      PassiveCardSizing.SnapRows(5, -36, 17) == 3 &&
      PassiveCardSizing.SnapRows(5, -1000, 17) == 1 &&
      PassiveCardSizing.SnapRows(5, 1000, 17) == 17,
    "Card resize snaps to a whole row and respects contents");
var heightSettings = new UserSettings();
heightSettings.ForClaim("55").SetPreferredPassiveRows("Smelters", "44", 9);
heightSettings.ForClaim("55").SetPreferredPassiveRows("Kilns", "44", 2);
heightSettings.ForClaim("55").SetPreferredPassiveRows("Smelters", "45", 7);
heightSettings.ForClaim("55").FavoriteCharacterIds.Add("44");
var heightRoundTrip = JsonSerializer.Deserialize<UserSettings>(
    JsonSerializer.Serialize(heightSettings))!;
var heightPrefs = heightRoundTrip.ForClaim("55");
Check(heightPrefs.PreferredPassiveRows("Smelters", "44") == 9 &&
      heightPrefs.PreferredPassiveRows("Kilns", "44") == 2 &&
      heightPrefs.PreferredPassiveRows("Smelters", "45") == 7 &&
      heightRoundTrip.ForClaim("66").PreferredPassiveRows("Smelters", "44") == 5,
    "Card heights persist separately per claim, station and player");
heightPrefs.ResetPassiveLayout();
Check(heightPrefs.PreferredPassiveRows("Smelters", "44") == 5 &&
      heightPrefs.PreferredPassiveRows("Kilns", "44") == 5 &&
      heightPrefs.FavoriteCharacterIds.Contains("44"),
    "Layout reset restores card heights without changing favorites");

// Audio settings defaults, bounded input and snapshot-only transitions.
var audio = new AudioPreferences();
Check(!audio.Enabled && audio.Repeats == 1 && audio.RepeatDelayMs == 250 &&
    audio.Volume == 70 && audio.KeepWhenHidden && audio.Stations.Count == 10,
    "Audio preferences default to silent with all stations available");
audio.Repeats = 100; audio.RepeatDelayMs = 9000; audio.Volume = -2;
audio.Characters.Add(new NotificationCharacter { Id = "12", Name = "Example", Selected = true });
audio.Normalize();
Check(audio.Repeats == 10 && audio.RepeatDelayMs == 5000 && audio.Volume == 0 &&
    audio.Includes(jobs[0]) && !audio.Includes(jobs[6]), "Audio validation and explicit character filtering");
var audioRoundTrip = JsonSerializer.Deserialize<UserSettings>(
    JsonSerializer.Serialize(new UserSettings { Audio = audio }))!;
Check(audioRoundTrip.Audio.Characters.Single().Id == "12" &&
    audioRoundTrip.Audio.RepeatDelayMs == 5000, "Global audio settings persist");
Check(PassiveNotifications.GroupingWindow(null).TotalSeconds == 10 &&
      PassiveNotifications.GroupingWindow(300).TotalSeconds == 10 &&
      PassiveNotifications.GroupingWindow(900).TotalSeconds == 10 &&
      PassiveNotifications.GroupingWindow(3600).TotalSeconds == 36 &&
      PassiveNotifications.GroupingWindow(7200).TotalSeconds == 60,
      "Duration-proportional grouping is bounded");
var alarm = new PassiveNotifications();
var jobA = jobs[0] with { DurationSeconds = 3600, Timestamp = start.AddHours(-1) };
var jobB = jobs[1] with { DurationSeconds = 7200, Timestamp = start.AddHours(-2).AddSeconds(12) };
var doneA = jobA with { Status = "Complete" };
var doneB = jobB with { Status = "Complete" };
alarm.Observe([doneA], start);
Check(!alarm.HasPending && !alarm.TakeReady(start), "Initial completed jobs never alert");
alarm.Reset();
alarm.Observe([jobA, jobB], start.AddSeconds(-1));
alarm.Observe([doneA, jobB], start);
Check(alarm.HasPending && alarm.Deadline == start.AddSeconds(36) &&
    !alarm.TakeReady(start), "Known upcoming craft holds first batch");
alarm.Observe([doneA, doneB], start.AddSeconds(12));
Check(alarm.Deadline == start.AddSeconds(36) &&
    alarm.TakeReady(start.AddSeconds(12)), "Second completion joins batch without extending deadline");
alarm.Observe([doneA, doneB], start.AddSeconds(13));
Check(!alarm.TakeReady(start.AddSeconds(13)), "Repeated snapshots do not duplicate alerts");
alarm.Reset();
alarm.Observe([jobA, jobB], start);
alarm.Observe([doneA, jobB], start);
Check(!alarm.TakeReady(start.AddSeconds(35)) && alarm.TakeReady(start.AddSeconds(36)),
    "Fixed deadline prevents indefinite postponement");
alarm.Reset();
alarm.Observe([jobA], start);
alarm.Observe([doneA], start.AddSeconds(1));
Check(alarm.TakeReady(start.AddSeconds(1)), "Isolated completion is immediately ready");
// Short tanning crafts finishing a few seconds apart share one alert.
alarm.Reset();
var shortA = jobA with { DurationSeconds = 300, Timestamp = start.AddSeconds(-300) };
var shortB = jobB with { DurationSeconds = 300, Timestamp = start.AddSeconds(-296) };
var shortC = jobA with { Id = "short-third", DurationSeconds = 300, Timestamp = start.AddSeconds(-292) };
alarm.Observe([shortA, shortB, shortC], start.AddSeconds(-1));
alarm.Observe([shortA with { Status = "Complete" }, shortB, shortC], start);
Check(alarm.Deadline == start.AddSeconds(10) && !alarm.TakeReady(start),
    "Short crafts have at least ten seconds to group known upcoming completions");
alarm.Observe([shortA with { Status = "Complete" }, shortB with { Status = "Complete" }, shortC], start.AddSeconds(4));
Check(!alarm.TakeReady(start.AddSeconds(4)), "Second short craft stays in the batch");
alarm.Observe([shortA with { Status = "Complete" }, shortB with { Status = "Complete" }, shortC with { Status = "Complete" }], start.AddSeconds(8));
Check(alarm.Deadline == start.AddSeconds(10) && alarm.TakeReady(start.AddSeconds(8)),
    "Three closely spaced short crafts produce one prompt alert");

alarm.Reset();
alarm.Observe([doneB], start.AddMinutes(1));
Check(!alarm.HasPending, "Claim switch or resume establishes a fresh silent baseline");
foreach (var sound in AudioSounds.BuiltIns)
{
    using var resource = typeof(AudioSounds).Assembly.GetManifestResourceStream(
        "ClaimCRAFTs.Assets.Sounds." + sound.Id + ".wav");
    Check(resource is not null && resource.Length > 44, "Embedded WAV: " + sound.Name);
}

if (failures.Count == 0)
{
    Console.WriteLine("All passive crafting and preference checks passed.");
    return 0;
}
Console.Error.WriteLine("Failed checks:\n" + string.Join("\n", failures));
return 1;
