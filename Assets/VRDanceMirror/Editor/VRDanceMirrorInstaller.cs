using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using Object = UnityEngine.Object;

public static partial class VRDanceMirrorBuilder
{
     [Serializable]
    public class Settings
    {
        public string MenuPrefix = DefaultMenuPrefix;
        public int StartShow = ShowDefault;
        public int People = PeopleDefault;
        public int PeopleMax = PeopleMaxDefault;
        public bool SideBySide = true;
        public bool HideEdge = false;
        public bool IsPackageDefault()
        { return StartShow == ShowDefault && (People == PeopleDefault && PeopleMax == PeopleMaxDefault) && !HideEdge; }
        public bool Same(Settings o)
        {
            return o != null && MenuPrefix == o.MenuPrefix && StartShow == o.StartShow && People == o.People && PeopleMax == o.PeopleMax &&
                   SideBySide == o.SideBySide && HideEdge == o.HideEdge;
        }
        public Settings Copy() { return (Settings)MemberwiseClone(); }
        public int Receivers() { return SideBySide ? Slabs * SlabCols : Slabs; }
         public int PeopleLimit() { return SideBySide ? PeopleMaxLimit : Mathf.Min(PeopleMaxLimit, Slabs); }
        public void Clamp()
        {
            MenuPrefix = string.Join("/", (MenuPrefix ?? "").Split('/').Select(x => x.Trim()).Where(x => x.Length > 0));
            if (MenuPrefix.Length == 0) MenuPrefix = DefaultMenuPrefix;
            PeopleMax = Mathf.Clamp(PeopleMax, 2, PeopleLimit()); People = Mathf.Clamp(People, 1, PeopleMax);
        }
    }

     public class MirrorException : Exception
    {
        public readonly string Code;
        public MirrorException(string code, string message) : base(message) { Code = code; }
    }

    public const string ObjectName = "VRDanceMirror";
    public const int ContactLimit = 256;
    static string StockParamsPath => Gen + "/VRDanceMirror Parameters.asset";
    static string ControllerPath => Gen + "/VRDanceMirror FX.controller";

    [MenuItem("Tools/VR Dance Mirror/Install on selected avatar...")]
    public static void InstallMenu() { VRDanceMirrorInstallWindow.Open(); }

    [MenuItem("Tools/VR Dance Mirror/Remove from selected avatar")]
    public static void RemoveMenu()
    {
        var root = SelectedAvatar();
        if (root != null && AdditionNotes(FindInstalled(root)).Count > 0) { VRDanceMirrorInstallWindow.Open(); return; }
        int n = root == null ? 0 : Remove(root);
        Debug.Log(Product + ": " + (n > 0 ? "removed from " + root.name + ". Undo brings it back." : "no mirror found on " + (root == null ? "the selection" : root.name) + "."));
    }
    [MenuItem("Tools/VR Dance Mirror/Remove from selected avatar", true)]
    static bool RemoveMenuEnabled() { return SelectedAvatar() != null; }

    static GameObject SelectedAvatar()
    {
        var desc = Selection.activeGameObject == null ? null : Selection.activeGameObject.GetComponentInParent<VRCAvatarDescriptor>(true);
        return desc == null || EditorUtility.IsPersistent(desc) ? null : desc.gameObject;
    }

    static IEnumerable<MonoBehaviour> VfComponents(GameObject go)
    { return go.GetComponents<MonoBehaviour>().Where(m => m != null && m.GetType().FullName.StartsWith("VF.", StringComparison.Ordinal)); }

     static List<KeyValuePair<string, Object>> VfAssets(SerializedObject so)
    {
        var found = new List<KeyValuePair<string, Object>>();
        var it = so.GetIterator();
        while (it.Next(true))
        {
            if (it.propertyType != SerializedPropertyType.ObjectReference || it.name != "objRef") continue;
            var asset = it.objectReferenceValue;
            string path = it.propertyPath;
            if (asset == null)
            {
                var id = so.FindProperty(path.Substring(0, path.Length - "objRef".Length) + "id");
                string guid = id == null || string.IsNullOrEmpty(id.stringValue) ? "" : id.stringValue.Split('|')[0];
                string assetPath = guid.Length == 32 ? AssetDatabase.GUIDToAssetPath(guid) : "";
                if (assetPath.Length > 0) asset = AssetDatabase.LoadAssetAtPath<Object>(assetPath);
            }
            if (asset != null) found.Add(new KeyValuePair<string, Object>(path, asset));
        }
        return found;
    }

     public static List<GameObject> FindInstalled(GameObject avatarRoot)
    {
        var list = new List<GameObject>();
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        foreach (var t in avatarRoot.GetComponentsInChildren<Transform>(true))
        {
            bool mirror = t.Find(CreditObject) != null && t.Find(EyePath) != null;
            if (!mirror && ctrl != null && t.Find(EyePath) != null)
                mirror = VfComponents(t.gameObject).Any(m => VfAssets(new SerializedObject(m)).Any(a => a.Value == ctrl));
            if (mirror && t != avatarRoot.transform && OwnerOf(t) == avatarRoot.transform) list.Add(t.gameObject);
        }
        return list;
    }

    static Transform OwnerOf(Transform t)
    {
        while (t != null && t.GetComponent<VRCAvatarDescriptor>() == null) t = t.parent;
        return t;
    }

    static VRCExpressionParameters ParamsOf(GameObject mirror)
    {
        return VfComponents(mirror).SelectMany(m => VfAssets(new SerializedObject(m))).Select(a => a.Value).OfType<VRCExpressionParameters>().FirstOrDefault();
    }

     static IEnumerable<string> SpotNames(int cols)
    { return Enumerable.Range(0, Slabs).SelectMany(k => Enumerable.Range(0, cols).Select(c => cols == 1 ? "Spot " + (k + 1) : CellName(k, c))); }

     static int SpotColumns(Transform sense)
    {
        if (sense == null) return 0;
        var there = sense.GetComponentsInChildren<VRCContactReceiver>(true).Select(r => r.transform.parent == sense ? r.name : "").OrderBy(n => n, StringComparer.Ordinal).ToList();
        for (int cols = 1; cols <= SlabCols; cols++)
            if (there.SequenceEqual(SpotNames(cols).OrderBy(n => n, StringComparer.Ordinal))) return cols;
        return 0;
    }

     static List<string> AddedParts(GameObject mirror)
    {
        int cols = SpotColumns(mirror.transform.Find(SensePath));
        var ours = new Dictionary<string, int>();
        Action<string> expect = key => { int n; ours.TryGetValue(key, out n); ours[key] = n + 1; };
        Action<Transform, string> note = null;
        note = (t, path) =>
        {
            foreach (var c in t.GetComponents<Component>()) if (c != null) expect(path + "|" + c.GetType().FullName);
            foreach (Transform child in t)
            {
                if (cols == 1 && path == "/" + SensePath && SpotNames(2).Contains(child.name)) continue;
                expect(path + "/" + child.name); note(child, path + "/" + child.name);
            }
        };
        note(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).transform, "");
        if (cols != 2)
            foreach (var n in SpotNames(1))
            {
                string path = "/" + SensePath + "/" + n;
                expect(path); expect(path + "|" + typeof(Transform).FullName); expect(path + "|" + typeof(VRCContactReceiver).FullName);
            }

        var added = new List<string>();
        Func<string, bool> take = key => { int n; if (!ours.TryGetValue(key, out n) || n == 0) return false; ours[key] = n - 1; return true; };
        Action<Transform, string> walk = null;
        walk = (t, path) =>
        {
            foreach (var c in t.GetComponents<Component>())
                if (c == null) added.Add("a missing script on " + t.name);
                else if (!take(path + "|" + c.GetType().FullName)) added.Add(c.GetType().Name + " on " + t.name);
            foreach (Transform child in t)
                if (take(path + "/" + child.name)) walk(child, path + "/" + child.name);
                else added.Add(child.name);
        };
        walk(mirror.transform, "");
        return added;
    }

     public static Settings ReadSettings(GameObject mirror) { bool complete; return ReadSettings(mirror, out complete); }
    public static Settings ReadSettings(GameObject mirror, out bool complete)
    {
        var set = new Settings();
        int menus = 0;
        foreach (var m in VfComponents(mirror))
        {
            var it = new SerializedObject(m).GetIterator();
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.String && it.name == "prefix" && it.propertyPath.Contains("menus")) { set.MenuPrefix = it.stringValue; menus++; }
        }
        var sense = mirror.transform.Find(SensePath);
        int cols = SpotColumns(sense);
        Func<int, bool> any = c => SpotNames(c).Any(n => sense.Find(n) != null);
        set.SideBySide = cols == 2 || (cols == 0 && (sense == null || any(2) || !any(1)));
        var prms = ParamsOf(mirror);
        if (prms != null && prms.parameters != null)
        {
            Func<string, float, float> def = (n, fallback) => { var p = prms.parameters.FirstOrDefault(x => x.name == n); return p == null ? fallback : p.defaultValue; };
            set.StartShow = Mathf.Clamp(Mathf.RoundToInt(def(PShow, ShowDefault)), ShowRange, ShowEveryone);
            set.PeopleMax = Mathf.RoundToInt(def(PPeopleSpan, PeopleSpan01(PeopleMaxDefault)) * (PeopleMaxLimit - 1)) + 1;
            set.People = Mathf.RoundToInt(def(PPeople, PeopleDial(PeopleDefault, PeopleMaxDefault)) * (set.PeopleMax - 1)) + 1;
            set.HideEdge = def(PNoEdge, 0) > 0.5f;
        }
        complete = VfComponents(mirror).Count() == 1 && menus == 1 && cols != 0 &&
                   VfComponents(mirror).SelectMany(m => VfAssets(new SerializedObject(m))).Count(a => a.Value is VRCExpressionParameters) == 1 &&
                   prms != null && prms.parameters != null && new[] { PShow, PPeople, PPeopleSpan, PNoEdge }.All(n => prms.parameters.Count(p => p.name == n) == 1);
        set.Clamp();
        return set;
    }

    static Transform HeadOf(GameObject avatarRoot)
    {
        var anim = avatarRoot.GetComponent<Animator>();
        return anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
    }

     public class Status
    {
        public MirrorException Problem;
        public List<GameObject> Installed = new List<GameObject>();
        public List<string> Notes = new List<string>();
        public bool CanRemove;
    }

    public static Status Inspect(GameObject avatarRoot, Settings set)
    {
        var st = new Status();
        bool scene = avatarRoot != null && !EditorUtility.IsPersistent(avatarRoot) && avatarRoot.GetComponent<VRCAvatarDescriptor>() != null;
        if (scene) st.Installed = FindInstalled(avatarRoot);
        st.CanRemove = st.Installed.Count > 0;
        string code; string message = FindProblem(avatarRoot, st.Installed, out code);
        if (message != null) st.Problem = new MirrorException(code, message);
        else st.Notes = NotesFor(avatarRoot, set, st.Installed);
        st.Notes.AddRange(AdditionNotes(st.Installed));
        return st;
    }

     public static string Problem(GameObject avatarRoot) { var p = Inspect(avatarRoot, new Settings()).Problem; return p == null ? null : p.Message; }
    public static List<string> Notes(GameObject avatarRoot, Settings set) { return Inspect(avatarRoot, set).Notes; }

    static string FindProblem(GameObject avatarRoot, List<GameObject> installed, out string code)
    {
        code = "no-avatar";
        if (avatarRoot == null) return "Drag your avatar from the Hierarchy into the Avatar field (the object with the VRC Avatar Descriptor).";
        code = "prefab-file";
        if (EditorUtility.IsPersistent(avatarRoot)) return "This is a prefab file from the Project window. Drag the avatar that is in your scene from the Hierarchy.";
        code = "no-descriptor";
        if (avatarRoot.GetComponent<VRCAvatarDescriptor>() == null) return avatarRoot.name + " has no VRC Avatar Descriptor. Pick the object that has it.";
        code = "vrcfury-missing";
        if (FindType("com.vrcfury.api.FuryComponents") == null) return "VRCFury is missing. Add it to this project in VCC or ALCOM (https://vrcfury.com), let Unity finish loading, then try again.";
        code = "package-files-missing";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null || AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(StockParamsPath) == null)
            return "Files of " + Product + " are missing. Install the package again (VCC, ALCOM or the .unitypackage), then try again.";
        code = "no-humanoid-head";
        if (HeadOf(avatarRoot) == null) return avatarRoot.name + " needs a humanoid rig with a Head bone. Set the model's Rig to Humanoid in its import settings.";
        var s = avatarRoot.transform.localScale;
        float max = Mathf.Max(s.x, s.y, s.z), min = Mathf.Min(s.x, s.y, s.z);
        code = "scale-uneven-or-zero";
        if (min < 0.0001f || max - min > max * 0.01f) return avatarRoot.name + " has the scale " + s.ToString("0.###") + ". X, Y and Z must be the same and above 0.";
        code = "parent-scaled";
        var parent = avatarRoot.transform.parent;
        if (parent != null && (parent.lossyScale - Vector3.one).magnitude > 0.001f)
            return avatarRoot.name + " sits under " + parent.name + ", which is scaled. Move the avatar out of it, or set that object's scale to 1.";
        code = "several-mirrors";
        if (installed.Count > 1) return "This avatar has " + installed.Count + " mirrors (" + string.Join(", ", installed.Select(x => x.name)) + "). Press Remove from avatar, then Install.";
        code = null;
        return null;
    }

    static List<string> AdditionNotes(List<GameObject> installed)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) return new List<string>();
        return installed.Select(AddedParts).Where(extra => extra.Count > 0).Select(extra => "Something was added inside the mirror: " +
            string.Join(", ", extra.Take(5)) + ". Update and Remove take it away too, so move it out first if you need it.").ToList();
    }

    static List<string> NotesFor(GameObject avatarRoot, Settings set, List<GameObject> installed)
    {
        var notes = new List<string>();
        foreach (var m in installed)
        {
            bool complete; ReadSettings(m, out complete);
            if (!complete) notes.Add("Not all settings of the mirror on this avatar could be read. Check them under Settings before you press Update.");
        }
        int others = avatarRoot.GetComponentsInChildren<ContactBase>(true).Count(c => !installed.Any(m => c.transform.IsChildOf(m.transform)));
        if (others + set.Receivers() > ContactLimit)
            notes.Add("This avatar would have " + (others + set.Receivers()) + " contacts. VRChat allows " + ContactLimit + ", so the upload can fail. Turning off Count side by side saves " + Slabs + ".");
        if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android || EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS)
            notes.Add("This project is set to a mobile platform. The mirror works on PC only and the VRChat SDK reports its cameras as an error there. Remove it from the avatar you upload for mobile.");
        return notes;
    }

    public static GameObject Install(GameObject avatarRoot, string menuPrefix, StringBuilder log)
    { return Install(avatarRoot, new Settings { MenuPrefix = menuPrefix }, log); }

     internal static Action<string> OnStep;

     public static GameObject Install(GameObject avatarRoot, Settings set, StringBuilder log)
    {
        set.Clamp();
        var status = Inspect(avatarRoot, set);
        if (status.Problem != null) throw status.Problem;
        var old = status.Installed.FirstOrDefault();

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        GameObject go = null; string newFile = null; bool registered = false;
        try
        {
            go = Configure(avatarRoot, set, old, out newFile, log);
            if (OnStep != null) OnStep("configured");
            Undo.RegisterCreatedObjectUndo(go, "Install " + Product); registered = true;
            if (old != null) Undo.DestroyObjectImmediate(old);
            if (OnStep != null) OnStep("swap");
            Undo.SetCurrentGroupName((old == null ? "Install " : "Update ") + Product);
            Undo.CollapseUndoOperations(group);
            return go;
        }
        catch
        {
            if (registered) Undo.RevertAllDownToGroup(group);
            if (go != null) Object.DestroyImmediate(go);
            if (newFile != null) AssetDatabase.DeleteAsset(newFile);
            throw;
        }
    }

     public static int Remove(GameObject avatarRoot)
    {
        if (avatarRoot != null && EditorUtility.IsPersistent(avatarRoot))
            throw new MirrorException("prefab-file", "This is a prefab file from the Project window. Pick the avatar that is in your scene, or open the prefab.");
        var list = Inspect(avatarRoot, new Settings()).Installed;
        if (list.Count == 0) return 0;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        try
        {
            foreach (var m in list)
            {
                if (m != null) Undo.DestroyObjectImmediate(m);
                if (OnStep != null) OnStep("remove");
            }
        }
        catch { Undo.RevertAllDownToGroup(group); throw; }
        Undo.SetCurrentGroupName("Remove " + Product);
        Undo.CollapseUndoOperations(group);
        return list.Count;
    }

    static GameObject Configure(GameObject avatarRoot, Settings set, GameObject old, out string newFile, StringBuilder log)
    {
        newFile = null;
        var desc = avatarRoot.GetComponent<VRCAvatarDescriptor>();
        var head = HeadOf(avatarRoot);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), avatarRoot.transform);
        try
        {
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var taken = new HashSet<string>(avatarRoot.transform.Cast<Transform>().Where(t => t != go.transform && (old == null || t != old.transform)).Select(t => t.name));
            string name = old != null ? old.name : ObjectName;
            for (int i = 2; taken.Contains(name); i++) name = ObjectName + " " + i;
            go.name = name;
            float s = avatarRoot.transform.localScale.x;
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one / s;
            go.transform.SetAsLastSibling();

            var rig = go.transform.Find(RigPath);
            var pc = rig.GetComponent<VRCParentConstraint>();
            pc.Sources.Clear();
            pc.Sources.Add(new VRCConstraintSource { SourceTransform = head, Weight = 1, ParentPositionOffset = Vector3.zero, ParentRotationOffset = Vector3.zero });
            pc.IsActive = true; pc.Locked = true;
            EditorUtility.SetDirty(pc);

            Vector3 view = avatarRoot.transform.position + avatarRoot.transform.rotation * desc.ViewPosition;
            var eye = go.transform.Find(EyePath);
            eye.localPosition = Quaternion.Inverse(head.rotation) * (view - head.position);
            eye.localRotation = Quaternion.Inverse(head.rotation) * avatarRoot.transform.rotation;
            EditorUtility.SetDirty(eye);

            SetMenuPrefix(go, set.MenuPrefix);

            var sense = go.transform.Find(SensePath);
            if (!set.SideBySide)
                for (int k = 0; k < Slabs; k++)
                {
                    for (int c = 0; c < SlabCols; c++) { var t = sense.Find(CellName(k, c)); if (t != null) Object.DestroyImmediate(t.gameObject); }
                    MakeSpot(sense.gameObject, k, 0, 1);
                }

            string prmsNote = "package defaults";
            var stock = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(StockParamsPath);
            if (!set.IsPackageDefault())
            {
                var wanted = Object.Instantiate(stock);
                foreach (var p in wanted.parameters)
                {
                    if (p.name == PShow) p.defaultValue = set.StartShow;
                    if (p.name == PPeople) p.defaultValue = PeopleDial(set.People, set.PeopleMax);
                    if (p.name == PPeopleSpan) p.defaultValue = PeopleSpan01(set.PeopleMax);
                    if (p.name == PNoEdge) p.defaultValue = set.HideEdge ? 1 : 0;
                }
                var use = old == null ? null : ParamsOf(old);
                if (use == null || use == stock || !SameParams(use, wanted))
                {
                    if (!AssetDatabase.IsValidFolder(InstalledFolder)) AssetDatabase.CreateFolder("Assets", Path.GetFileName(InstalledFolder));
                    string safe = new string(avatarRoot.name.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_').ToArray());
                    newFile = AssetDatabase.GenerateUniqueAssetPath(InstalledFolder + "/" + safe + " Parameters.asset");
                    AssetDatabase.CreateAsset(wanted, newFile);
                    AssetDatabase.SaveAssets();
                    use = wanted;
                }
                else Object.DestroyImmediate(wanted);
                prmsNote = AssetDatabase.GetAssetPath(use);
                SwapParams(go, stock, use, prmsNote);
            }
            Verify(go, set);

            log.AppendLine(Row("INSTALL", avatarRoot.name, "version=" + Version, old == null ? "new" : "replaces " + old.name,
                "head=" + AnimationUtility.CalculateTransformPath(head, avatarRoot.transform), "rootScale=" + F(s),
                "eyeLocal=" + eye.localPosition.ToString("F4"), "eyeRot=" + eye.localEulerAngles.ToString("F1"), "menu=" + set.MenuPrefix,
                "start=" + set.StartShow, "people=" + set.People + " of 1.." + set.PeopleMax, "spots=" + set.Receivers(), "hideEdge=" + set.HideEdge, "params=" + prmsNote));
            return go;
        }
        catch
        {
            Object.DestroyImmediate(go);
            if (newFile != null) { AssetDatabase.DeleteAsset(newFile); newFile = null; }
            throw;
        }
    }

    static bool SameParams(VRCExpressionParameters a, VRCExpressionParameters b)
    {
        if (a.parameters == null || a.parameters.Length != b.parameters.Length) return false;
        for (int i = 0; i < a.parameters.Length; i++)
        {
            var x = a.parameters[i]; var y = b.parameters[i];
            if (x.name != y.name || x.valueType != y.valueType || x.saved != y.saved || x.networkSynced != y.networkSynced || Mathf.Abs(x.defaultValue - y.defaultValue) > 1e-5f) return false;
        }
        return true;
    }

     static void Verify(GameObject go, Settings set)
    {
        const string Newer = " Your VRCFury version may store this differently: use Copy details and report it.";
        var vf = VfComponents(go).ToList();
        if (vf.Count != 1) throw new MirrorException("verify-component-count-" + vf.Count, "Expected one VRCFury component on the mirror, found " + vf.Count + ". Is VRCFury installed and free of errors?");
        var assets = VfAssets(new SerializedObject(vf[0])).Select(a => a.Value).ToList();
        if (assets.OfType<RuntimeAnimatorController>().Count() != 1 || assets.OfType<VRCExpressionsMenu>().Count() != 1 || assets.OfType<VRCExpressionParameters>().Count() != 1)
            throw new MirrorException("verify-links", "The mirror's controller, menu or parameters are not linked." + Newer);
        bool complete; var got = ReadSettings(go, out complete);
        if (!complete || !got.Same(set)) throw new MirrorException("verify-settings", "The chosen settings did not stick." + Newer);
    }

    static void SwapParams(GameObject fcObject, Object from, Object to, string toPath)
    {
        int n = 0;
        string guid = AssetDatabase.AssetPathToGUID(toPath);
        foreach (var mb in VfComponents(fcObject))
        {
            var so = new SerializedObject(mb);
            foreach (var h in VfAssets(so).Where(a => a.Value == from).Select(a => a.Key))
            {
                so.FindProperty(h).objectReferenceValue = to;
                string parent = h.Substring(0, h.Length - "objRef".Length);
                var id = so.FindProperty(parent + "id"); if (id != null) id.stringValue = guid + "|" + toPath;
                var g = so.FindProperty(parent + "guid"); if (g != null) g.stringValue = "";
                var f = so.FindProperty(parent + "fileID"); if (f != null) f.longValue = 0;
                n++;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        if (n != 1) throw new MirrorException("params-reference-" + n, "expected one parameters reference on the Full Controller, found " + n);
    }

    public static void SetMenuPrefix(GameObject fcObject, string prefix)
    {
        int n = 0;
        foreach (var mb in VfComponents(fcObject))
        {
            var so = new SerializedObject(mb);
            var it = so.GetIterator();
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.String && it.name == "prefix" && it.propertyPath.Contains("menus")) { it.stringValue = prefix; n++; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        if (n != 1) throw new MirrorException("menu-count-" + n, "expected one menu on the mirror's VRCFury component, found " + n + ". Is VRCFury installed and free of errors?");
    }
}
