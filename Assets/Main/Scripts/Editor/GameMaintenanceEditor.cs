using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// GameMaintenanceEditor
/// Draws the maintenance desk in the Inspector when Assets/Main/Scripts/Game Maintenance.asset is clicked. Four parts:
///  - Game switches: every switch in GameFeatures, read straight from the compiled class. Turning one on or off rewrites GameFeatures.cs and Unity recompiles,
///    which is the same change a programmer would make by hand, so what the Inspector shows and what the build does can never drift apart.
///  - Register: the list of features, content, scenes, data files, builds and known issues. Entries can be added, edited, archived (kept as a record) or deleted.
///  - Health check: counts taken from the project itself (words per language, scenes in Build Settings, data files, scripts), so a missing file is easy to spot.
///  - Chores: open the save folder, reset one part of the saved progress, and run the screen builders again.
/// Every button that throws something away asks first, and none of them touch the login of the account that is signed in.
/// </summary>
[CustomEditor(typeof(GameMaintenance))]
public class GameMaintenanceEditor : Editor
{
    private const string FeaturesFile = "Assets/Main/Scripts/8 Trophies/GameFeatures.cs";
    private static readonly string[] DataFiles =
    {
        "Assets/Main/Data/Wordle/Levels/wordle_levels_cebuano.json",
        "Assets/Main/Data/Phrasebook/phrases_cebuano.json",
        "Assets/Main/Data/Crossword/Puzzles/crossword_puzzles_cebuano.json",
        "Assets/Main/Data/Word Search/Puzzles/wordsearch_puzzles_cebuano.json",
        "Assets/Main/Data/Language Dictionary/cebuano.json",
        "Documentation/Supabase/Leaderboard_Setup.sql"
    };

    private bool showSwitches = true, showRegister = true, showHealth, showChores;
    private bool showArchived;
    private Vector2 scroll;

    public override void OnInspectorGUI()
    {
        var desk = (GameMaintenance)target;
        EditorGUILayout.LabelField("Lakbay Salita — maintenance", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Everything the team looks after in one place. Changes here are saved in the project, not in the player's game.", MessageType.None);
        EditorGUILayout.Space();

        DrawSwitches();
        DrawRegister(desk);
        DrawHealth();
        DrawChores(desk);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Handover note", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        string note = EditorGUILayout.TextArea(desk.handover, GUILayout.MinHeight(54));
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(desk, "Handover note");
            desk.handover = note;
            EditorUtility.SetDirty(desk);
        }
    }

    // ---------------------------------------------------------------- switches
    private void DrawSwitches()
    {
        showSwitches = EditorGUILayout.Foldout(showSwitches, "Game switches", true, EditorStyles.foldoutHeader);
        if (!showSwitches)
        {
            return;
        }
        EditorGUI.indentLevel++;
        FieldInfo[] fields = typeof(GameFeatures).GetFields(BindingFlags.Public | BindingFlags.Static);
        var flags = new List<FieldInfo>();
        foreach (FieldInfo f in fields)
        {
            if (f.FieldType == typeof(bool)) flags.Add(f);
        }
        if (flags.Count == 0)
        {
            EditorGUILayout.LabelField("GameFeatures has no switches.");
        }
        foreach (FieldInfo f in flags)
        {
            bool now = (bool)f.GetValue(null);
            EditorGUILayout.BeginHorizontal();
            bool wanted = EditorGUILayout.ToggleLeft(Spaced(f.Name), now);
            EditorGUILayout.LabelField(now ? "on" : "off", GUILayout.Width(40));
            EditorGUILayout.EndHorizontal();
            if (wanted != now)
            {
                WriteSwitch(f.Name, wanted);
            }
        }
        EditorGUILayout.LabelField("Written into " + Path.GetFileName(FeaturesFile) + "; Unity recompiles after a change.", EditorStyles.miniLabel);
        EditorGUI.indentLevel--;
        EditorGUILayout.Space();
    }

    /// <summary>"SurvivalEnabled" reads better as "Survival enabled".</summary>
    private static string Spaced(string name)
    {
        return Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
    }

    private static void WriteSwitch(string field, bool value)
    {
        string path = FeaturesFile;
        if (!File.Exists(path))
        {
            EditorUtility.DisplayDialog("Maintenance", "GameFeatures.cs was not found at " + path, "OK");
            return;
        }
        string text = File.ReadAllText(path);
        string pattern = @"(\b" + Regex.Escape(field) + @"\s*=\s*)(true|false)";
        if (!Regex.IsMatch(text, pattern))
        {
            EditorUtility.DisplayDialog("Maintenance", "Could not find " + field + " in GameFeatures.cs. Change it by hand.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Turn " + Spaced(field) + (value ? " on?" : " off?"),
                                         "This writes " + field + " = " + (value ? "true" : "false") + " into GameFeatures.cs and Unity will recompile.",
                                         value ? "Turn on" : "Turn off", "Cancel"))
        {
            return;
        }
        File.WriteAllText(path, Regex.Replace(text, pattern, "${1}" + (value ? "true" : "false")));
        AssetDatabase.ImportAsset(path);
        AssetDatabase.Refresh();
    }

    // ---------------------------------------------------------------- register
    private void DrawRegister(GameMaintenance desk)
    {
        showRegister = EditorGUILayout.Foldout(showRegister, "Register (" + desk.register.Count + ")", true, EditorStyles.foldoutHeader);
        if (!showRegister)
        {
            return;
        }
        EditorGUI.indentLevel++;
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Active " + desk.CountOf(GameMaintenance.Status.Active)
                                   + "   Planned " + desk.CountOf(GameMaintenance.Status.Planned)
                                   + "   Paused " + desk.CountOf(GameMaintenance.Status.Paused)
                                   + "   Archived " + desk.CountOf(GameMaintenance.Status.Archived));
        showArchived = EditorGUILayout.ToggleLeft("Show archived", showArchived, GUILayout.Width(120));
        EditorGUILayout.EndHorizontal();

        if (GUILayout.Button("Add an entry"))
        {
            Undo.RecordObject(desk, "Add entry");
            desk.Add("New entry", GameMaintenance.Kind.Feature, GameMaintenance.Status.Planned, string.Empty, string.Empty);
            EditorUtility.SetDirty(desk);
        }

        scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MaxHeight(420));
        GameMaintenance.Item remove = null;
        for (int i = 0; i < desk.register.Count; i++)
        {
            GameMaintenance.Item item = desk.register[i];
            if (item.status == GameMaintenance.Status.Archived && !showArchived)
            {
                continue;
            }
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.BeginHorizontal();
            item.name = EditorGUILayout.TextField(item.name);
            item.kind = (GameMaintenance.Kind)EditorGUILayout.EnumPopup(item.kind, GUILayout.Width(80));
            item.status = (GameMaintenance.Status)EditorGUILayout.EnumPopup(item.status, GUILayout.Width(80));
            EditorGUILayout.EndHorizontal();
            item.where = EditorGUILayout.TextField("Where", item.where);
            item.note = EditorGUILayout.TextField("Note", item.note);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("changed " + (string.IsNullOrEmpty(item.updated) ? "—" : item.updated), EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (item.status != GameMaintenance.Status.Archived && GUILayout.Button("Archive", GUILayout.Width(70)))
            {
                Undo.RecordObject(desk, "Archive entry");
                desk.Archive(item);
                EditorUtility.SetDirty(desk);
            }
            if (GUILayout.Button("Delete", GUILayout.Width(60))
                && EditorUtility.DisplayDialog("Delete the entry?", "\"" + item.name + "\" is removed from the register. Archive keeps it as a record instead.", "Delete", "Cancel"))
            {
                remove = item;
            }
            EditorGUILayout.EndHorizontal();
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(desk, "Edit entry");
                item.updated = GameMaintenance.Today;
                EditorUtility.SetDirty(desk);
            }
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
        if (remove != null)
        {
            Undo.RecordObject(desk, "Delete entry");
            desk.Remove(remove);
            EditorUtility.SetDirty(desk);
        }
        EditorGUI.indentLevel--;
        EditorGUILayout.Space();
    }

    // ---------------------------------------------------------------- health check
    private void DrawHealth()
    {
        showHealth = EditorGUILayout.Foldout(showHealth, "Health check", true, EditorStyles.foldoutHeader);
        if (!showHealth)
        {
            return;
        }
        EditorGUI.indentLevel++;
        for (int lang = 0; lang < WordleData.LanguageNames.Length; lang++)
        {
            int categories = WordleData.CategoryCount(lang);
            EditorGUILayout.LabelField(WordleData.LanguageNames[lang], categories + " topics, " + WordleData.TotalLevels(lang) + " Wordle words");
        }
        int enabled = 0;
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (s.enabled) enabled++;
        }
        EditorGUILayout.LabelField("Build Settings", enabled + " scenes switched on of " + EditorBuildSettings.scenes.Length);
        string[] scripts = Directory.GetFiles("Assets/Main/Scripts", "*.cs", SearchOption.AllDirectories);
        EditorGUILayout.LabelField("Scripts", scripts.Length + " C# files");
        EditorGUILayout.Space(2);
        foreach (string file in DataFiles)
        {
            bool there = File.Exists(file);
            EditorGUILayout.LabelField(there ? "OK" : "MISSING", Path.GetFileName(file));
        }
        EditorGUI.indentLevel--;
        EditorGUILayout.Space();
    }

    // ---------------------------------------------------------------- chores
    private void DrawChores(GameMaintenance desk)
    {
        showChores = EditorGUILayout.Foldout(showChores, "Chores", true, EditorStyles.foldoutHeader);
        if (!showChores)
        {
            return;
        }
        EditorGUI.indentLevel++;
        if (GUILayout.Button("Open the save folder of this computer"))
        {
            EditorUtility.RevealInFinder(SaveStore.Folder);
        }
        if (GUILayout.Button("Build the Survival screens again"))
        {
            Debug.Log(SurvivalBuilder.BuildAll());
        }
        if (GUILayout.Button("Build the Trophy screen again"))
        {
            Debug.Log(TrophyBuilder.BuildAll());
        }
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Clear part of the saved progress on this computer", EditorStyles.miniBoldLabel);
        Clear("Badges", "Every earned badge is forgotten.", AchievementTracker.Reset);
        Clear("Scores and weekly points", "The score records of the three mini-games are forgotten.", ResultsStore.Reset);
        Clear("Survival records", "Runs, best rounds, best score and the best run of each category are forgotten.", delegate
        {
            SurvivalRecords.Reset();
            SurvivalSession.Reset();
        });
        EditorGUILayout.LabelField("The account that is signed in is never touched by these.", EditorStyles.miniLabel);
        EditorGUI.indentLevel--;
    }

    private static void Clear(string what, string warning, System.Action action)
    {
        if (GUILayout.Button("Clear: " + what)
            && EditorUtility.DisplayDialog("Clear " + what.ToLowerInvariant() + "?", warning + "\n\nThis cannot be undone.", "Clear", "Cancel"))
        {
            action();
            Debug.Log("Maintenance: cleared " + what.ToLowerInvariant() + " on this computer.");
        }
    }
}
