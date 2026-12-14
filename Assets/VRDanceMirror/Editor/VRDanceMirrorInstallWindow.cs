using System.Text;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

public class VRDanceMirrorInstallWindow : EditorWindow
{
    VRCAvatarDescriptor avatar;
    VRDanceMirrorBuilder.Settings set = new VRDanceMirrorBuilder.Settings();
    static readonly string[] ShowNames = { "Within range", "Nearest people", "Only me", "Everyone" };
    static readonly int[] ShowValues = { VRDanceMirrorBuilder.ShowRange, VRDanceMirrorBuilder.ShowNearest, VRDanceMirrorBuilder.ShowMe, VRDanceMirrorBuilder.ShowEveryone };
    string last = "";

    public static void Open()
    {
        var w = GetWindow<VRDanceMirrorInstallWindow>(true, VRDanceMirrorBuilder.Product + " " + VRDanceMirrorBuilder.Version);
        var sel = Selection.activeGameObject;
        if (sel != null) w.avatar = sel.GetComponentInParent<VRCAvatarDescriptor>();
        w.minSize = new Vector2(420, 330);
        w.Show();
    }

    void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(VRDanceMirrorBuilder.Product + " " + VRDanceMirrorBuilder.Version + " by " + VRDanceMirrorBuilder.Author, EditorStyles.boldLabel);
            if (GUILayout.Button("x.com/nexrushvr", EditorStyles.linkLabel, GUILayout.ExpandWidth(false))) Application.OpenURL(VRDanceMirrorBuilder.AuthorX);
        }
        EditorGUILayout.Space();
        avatar = (VRCAvatarDescriptor)EditorGUILayout.ObjectField("Avatar", avatar, typeof(VRCAvatarDescriptor), true);
        set.MenuPrefix = EditorGUILayout.TextField(new GUIContent("Menu folder", "Where the mirror sits in your Expressions menu, e.g. Dance/Mirror"), set.MenuPrefix);
        set.StartShow = EditorGUILayout.IntPopup(new GUIContent("Start in", "Show mode for someone wearing the avatar for the first time"), set.StartShow,
            System.Array.ConvertAll(ShowNames, n => new GUIContent(n)), ShowValues);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Nearest people", EditorStyles.boldLabel);
        set.PeopleMax = EditorGUILayout.IntSlider(new GUIContent("Most people on the dial", "The How many people dial goes from 1 (0%) to this (100%)"), set.PeopleMax, 2, VRDanceMirrorBuilder.PeopleMaxLimit);
        set.People = EditorGUILayout.IntSlider(new GUIContent("Start at", "Where the dial starts"), set.People, 1, set.PeopleMax);
        set.SideBySide = EditorGUILayout.Toggle(new GUIContent("Count side by side",
            "On: each zone behind you is split left / right, so two people side by side count as two (" + VRDanceMirrorBuilder.Slabs * VRDanceMirrorBuilder.SlabCols +
            " contact receivers). Off: " + VRDanceMirrorBuilder.Slabs + " receivers, side by side counts as one."), set.SideBySide);
        EditorGUILayout.HelpBox("Dial: " + DialText(set.PeopleMax) + "\nAn avatar can't count players, so it counts occupied spots behind you. Treat N as \"about N\".", MessageType.None);
        EditorGUILayout.Space();
        set.HideEdge = EditorGUILayout.Toggle(new GUIContent("Start with the edge hidden", "The coloured border round the mirror (Options/Hide edge in game)"), set.HideEdge);
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(avatar == null))
            if (GUILayout.Button("Install", GUILayout.Height(30)))
            {
                var sb = new StringBuilder();
                try
                {
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(VRDanceMirrorBuilder.PrefabPath) == null) VRDanceMirrorBuilder.Build(sb);
                    Undo.RegisterFullObjectHierarchyUndo(avatar.gameObject, "Install VR Dance Mirror");
                    VRDanceMirrorBuilder.Install(avatar.gameObject, set, sb);
                    last = "Installed on " + avatar.name + ".";
                }
                catch (System.Exception e) { last = "Failed: " + e.Message; Debug.LogException(e); }
                Debug.Log(sb.ToString());
            }
        if (avatar == null) EditorGUILayout.HelpBox("Select your avatar (the object with the VRC Avatar Descriptor).", MessageType.Info);
        if (last.Length > 0) EditorGUILayout.HelpBox(last, MessageType.Info);
    }

    static string DialText(int max)
    {
        var sb = new StringBuilder();
        for (int n = 1; n <= max; n++) sb.Append(n == 1 ? "" : ", ").Append(Mathf.RoundToInt(VRDanceMirrorBuilder.PeopleDial(n, max) * 100)).Append("% = ").Append(n);
        return sb.ToString();
    }
}
