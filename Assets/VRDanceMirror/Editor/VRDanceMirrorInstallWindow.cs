using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

public class VRDanceMirrorInstallWindow : EditorWindow
{
    [SerializeField] VRCAvatarDescriptor avatar;
    [SerializeField] VRDanceMirrorBuilder.Settings set = new VRDanceMirrorBuilder.Settings();
    [SerializeField] bool showSettings;
    [SerializeField] string last = "", lastCode = "none";
    [SerializeField] bool lastFailed;
    [SerializeField] VRDanceMirrorBuilder.Settings loaded = new VRDanceMirrorBuilder.Settings();
    [SerializeField] int loadedMirrors;
    static readonly string[] ShowNames = { "Within range", "Nearest people", "Only me", "Everyone" };
    static readonly int[] ShowValues = { VRDanceMirrorBuilder.ShowRange, VRDanceMirrorBuilder.ShowNearest, VRDanceMirrorBuilder.ShowMe, VRDanceMirrorBuilder.ShowEveryone };
    Vector2 scroll;
    VRDanceMirrorBuilder.Status status = new VRDanceMirrorBuilder.Status();
    bool stale;

    public static void Open()
    {
        var w = GetWindow<VRDanceMirrorInstallWindow>(true, VRDanceMirrorBuilder.Product + " " + VRDanceMirrorBuilder.Version);
        w.minSize = new Vector2(400, 300);
        w.TakeSelection();
        w.Show();
    }

    void OnEnable() { Undo.undoRedoPerformed += UndoRedo; Recheck(false); }
    void OnDisable() { Undo.undoRedoPerformed -= UndoRedo; }
    void OnFocus() { stale = true; }
    void OnHierarchyChange() { stale = true; }
    void OnInspectorUpdate() { if (stale) { Recheck(false); Repaint(); } }
    void OnSelectionChange() { if (avatar == null) { TakeSelection(); Repaint(); } }
    void UndoRedo() { last = ""; lastFailed = false; lastCode = "undo"; Recheck(false); Repaint(); }

    void TakeSelection()
    {
        var sel = Selection.activeGameObject;
        var found = sel == null ? null : sel.GetComponentInParent<VRCAvatarDescriptor>(true);
        if (found != null) SetAvatar(found); else Recheck(false);
    }

     public void SetAvatar(VRCAvatarDescriptor a)
    {
        avatar = a; last = ""; lastFailed = false; lastCode = "none";
        Recheck(true);
    }

     bool Recheck(bool reload)
    {
        stale = false;
        var go = avatar == null ? null : avatar.gameObject;
        status = VRDanceMirrorBuilder.Inspect(go, set);
        var now = status.Installed.Count == 1 ? VRDanceMirrorBuilder.ReadSettings(status.Installed[0]) : new VRDanceMirrorBuilder.Settings();
        if (!reload && now.Same(loaded) && status.Installed.Count == loadedMirrors) return false;
        set = now; loaded = now.Copy(); loadedMirrors = status.Installed.Count;
        status = VRDanceMirrorBuilder.Inspect(go, set);
        return true;
    }

    void OnGUI()
    {
        System.Action pressed = null;
        scroll = EditorGUILayout.BeginScrollView(scroll);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(VRDanceMirrorBuilder.Product + " " + VRDanceMirrorBuilder.Version + " by " + VRDanceMirrorBuilder.Author, EditorStyles.boldLabel);
            if (GUILayout.Button("x.com/nexrushvr", EditorStyles.linkLabel, GUILayout.ExpandWidth(false))) Application.OpenURL(VRDanceMirrorBuilder.AuthorX);
        }
        EditorGUILayout.Space();
        var picked = (VRCAvatarDescriptor)EditorGUILayout.ObjectField(new GUIContent("Avatar", "Drag your avatar here from the Hierarchy"), avatar, typeof(VRCAvatarDescriptor), true);
        if (picked != avatar) pressed = () => SetAvatar(picked);
        bool update = status.Installed.Count == 1;
        if (status.Problem != null) EditorGUILayout.HelpBox(status.Problem.Message, avatar == null ? MessageType.Info : MessageType.Error);
        else if (update) EditorGUILayout.HelpBox("This avatar has a mirror. Its settings are loaded below. Update puts in version " + VRDanceMirrorBuilder.Version + " with the settings you see.", MessageType.Info);
        foreach (var n in status.Notes) EditorGUILayout.HelpBox(n, MessageType.Warning);

        EditorGUI.BeginChangeCheck();
        showSettings = EditorGUILayout.Foldout(showSettings, "Settings (the defaults work for most people)", true);
        if (showSettings) SettingsGUI();
        if (EditorGUI.EndChangeCheck()) stale = true;

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(status.Problem != null))
            if (GUILayout.Button(update ? "Update" : "Install", GUILayout.Height(30))) pressed = PressInstall;
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!status.CanRemove))
                if (GUILayout.Button("Remove from avatar")) pressed = PressRemove;
            if (GUILayout.Button(new GUIContent("Copy details", "Versions, settings and the last result, for a bug report"))) EditorGUIUtility.systemCopyBuffer = Details();
        }
        if (last.Length > 0) EditorGUILayout.HelpBox(last, lastFailed ? MessageType.Error : MessageType.Info);
        EditorGUILayout.EndScrollView();
        if (pressed != null) { pressed(); Repaint(); GUIUtility.ExitGUI(); }
    }

    void SettingsGUI()
    {
        using (new EditorGUI.IndentLevelScope())
        {
            set.MenuPrefix = EditorGUILayout.TextField(new GUIContent("Menu folder", "Where the mirror sits in your Expressions menu, e.g. Dance/Mirror"), set.MenuPrefix);
            set.StartShow = EditorGUILayout.IntPopup(new GUIContent("Start in", "Show mode for someone wearing the avatar for the first time"), set.StartShow,
                System.Array.ConvertAll(ShowNames, n => new GUIContent(n)), ShowValues);
            set.HideEdge = EditorGUILayout.Toggle(new GUIContent("Start with the edge hidden", "The coloured border round the mirror (Options/Hide edge in game)"), set.HideEdge);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Nearest people", EditorStyles.boldLabel);
            set.SideBySide = EditorGUILayout.Toggle(new GUIContent("Count side by side",
                "On: each zone behind you is split left / right, so two people side by side count as two (" + VRDanceMirrorBuilder.Slabs * VRDanceMirrorBuilder.SlabCols +
                " contact receivers). Off: " + VRDanceMirrorBuilder.Slabs + " receivers, side by side counts as one."), set.SideBySide);
            set.PeopleMax = EditorGUILayout.IntSlider(new GUIContent("Most people on the dial", "The How many people dial goes from 1 (0%) to this (100%)"), Mathf.Min(set.PeopleMax, set.PeopleLimit()), 2, set.PeopleLimit());
            set.People = EditorGUILayout.IntSlider(new GUIContent("Start at", "Where the dial starts"), Mathf.Min(set.People, set.PeopleMax), 1, set.PeopleMax);
            EditorGUILayout.HelpBox("Dial: " + DialText(set.PeopleMax) + "\nAn avatar can't count players, so it counts occupied spots behind you. Treat N as \"about N\".", MessageType.None);
        }
    }

     public void PressInstall()
    {
        if (Recheck(false)) { last = "The mirror on this avatar was changed somewhere else. Its settings are loaded now. Check them and press the button again."; lastCode = "changed-elsewhere"; lastFailed = false; return; }
        var sb = new StringBuilder();
        bool update = status.Installed.Count == 1;
        try
        {
            VRDanceMirrorBuilder.Install(avatar.gameObject, set, sb);
            Debug.Log(sb.ToString());
            Result((update ? "Updated on " : "Installed on ") + avatar.name + ". Next: save your scene and upload your avatar as usual. In VRChat, open your Expressions menu and turn on " +
                   set.MenuPrefix.Replace("/", " > ") + " > Mirror.", update ? "updated" : "installed", false);
        }
        catch (System.Exception e) { Debug.LogException(e); Result("Nothing was changed. " + e.Message, Code(e), true); }
    }

     public void PressRemove()
    {
        try { VRDanceMirrorBuilder.Remove(avatar.gameObject); Result("Removed from " + avatar.name + ". Undo brings it back.", "removed", false); }
        catch (System.Exception e) { Debug.LogException(e); Result("Nothing was changed. " + e.Message, Code(e), true); }
    }

    static string Code(System.Exception e)
    { var known = e as VRDanceMirrorBuilder.MirrorException; return "failed: " + (known != null ? known.Code : e.GetType().Name); }

    void Result(string text, string code, bool failed) { last = text; lastCode = code; lastFailed = failed; Recheck(false); }

     public string Details()
    {
        return VRDanceMirrorBuilder.Product + " " + VRDanceMirrorBuilder.Version + " (" + (VRDanceMirrorBuilder.Folder.StartsWith("Packages/") ? "VCC / ALCOM" : ".unitypackage") + ")\n" +
               "VRChat SDK " + PackageVersion("com.vrchat.avatars") + ", VRCFury " + PackageVersion("com.vrcfury.vrcfury") + ", Unity " + Application.unityVersion +
               ", platform " + EditorUserBuildSettings.activeBuildTarget + "\n" +
               "Mirrors on the avatar: " + status.Installed.Count + ", start " + ShowNames[Mathf.Clamp(set.StartShow, 0, 3)] + ", people " + set.People + " of " + set.PeopleMax + ", side by side " + set.SideBySide + ", edge hidden " + set.HideEdge + "\n" +
               "Check: " + (status.Problem == null ? "ready" : status.Problem.Code) + ", notes: " + status.Notes.Count + "\n" +
               "Last result: " + lastCode + "\n";
    }

    static string PackageVersion(string id)
    {
        var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + id + "/package.json");
        return info == null ? "not found" : info.version;
    }

    static string DialText(int max)
    {
        var sb = new StringBuilder();
        for (int n = 1; n <= max; n++) sb.Append(n == 1 ? "" : ", ").Append(Mathf.RoundToInt(VRDanceMirrorBuilder.PeopleDial(n, max) * 100)).Append("% = ").Append(n);
        return sb.ToString();
    }
}
