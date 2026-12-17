using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Compilation;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using Object = UnityEngine.Object;

public static class VRDanceMirrorBuilder
{
    public const string Version = "0.9.6";
    public const string Product = "VR Dance Mirror";
    public const string Author = "NexRush", AuthorX = "https://x.com/nexrushvr";
    public const string Credit = Product + " by NexRush - x.com/nexrushvr";
    public const string CreditObject = "(c) NexRush - X @nexrushvr - " + Product;
    public static string Folder
    {
        get
        {
            var asmdefPath = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName("VRDanceMirror.Editor");
            if (string.IsNullOrEmpty(asmdefPath)) return "Assets/VRDanceMirror";
            return Path.GetDirectoryName(Path.GetDirectoryName(asmdefPath)).Replace('\\', '/');
        }
    }
    public static string Gen => Folder + "/Generated";
    public static string PrefabPath => Folder + "/VRDanceMirror.prefab";
    public const string InstalledFolder = "Assets/VR Dance Mirror Installed";
    public const string ShaderName = "VRDanceMirror/Screen";
    public const string DefaultMenuPrefix = "VR Dance Mirror";

    public const float MirrorDistance = 1.0f;
    public const float ScreenW = 0.72f, ScreenH = 1.26f;
    public const float SizeMin = 0.6f, SizeMax = 1.5f;
    public const float SizeDefault01 = (0.8f - SizeMin) / (SizeMax - SizeMin);
    public const float PitchLow = 40f, PitchHigh = -15f;
    public const float HeightDefault01 = 40f / 55f;
    public const float ScreenDrop = 0.357f;
    public const float Ipd = 0.063f;
    public const float SensorH = 24f, SensorW = SensorH * 4f / 7f;
    public const int RtW = 768, RtH = 1344, RtMsaa = 2;
    public const float NearPad = 0.03f;
    public const float LowResScale = 0.66f;

    public const float RangeMin = 0.4f, RangeMax = 8f, RangeDefault01 = 0.2f;
    public const int Slabs = 7, SlabCols = 2;
    public const float SlabStep = 0.7f, SlabRadius = 0.42f, SenseDrop = 0.2f, BodyMargin = 0.35f, CoverMargin = 1.3f;
    public static float SlabCenter(int k) { return k * SlabStep; }
    public static float SlabBack(int k) { return SlabCenter(k) + SlabStep * 0.5f; }
    public static float SlabFar(int k) { return FarFor(SlabBack(k) + BodyMargin); }
    public static float SlabHalfWidth(int k) { return Mathf.Max(0.8f, (2f * MirrorDistance + SlabBack(k)) * ScreenW * SizeAt(SizeDefault01) * 0.5f / MirrorDistance * CoverMargin); }
    public const int PeopleDefault = 2, PeopleMaxDefault = 5, PeopleMaxLimit = 8;
    public const float BorderWidth = 0.006f;
    public const float MeOnlyRadius = 1.5f, EveryoneFar = 400f;

    public const int LayerPlayer = 9, LayerMirrorReflection = 18;
    static readonly int[] WorldLayers = { 0, 1, 2, 4, 8, 11, 13, 14, 17, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31 };

    public const string P = "VRDanceMirror/";
    public const string POn = P + "On", PShow = P + "Show", PRange = P + "Range", PSize = P + "Size", PHeight = P + "Height",
        POpacity = P + "Opacity", PWorld = P + "World", PSeeThrough = P + "SeeThrough", PStereo = P + "Stereo",
        PLevel = P + "Level", PPin = P + "Pin", PDebug = P + "Debug", PLowRes = P + "LowRes",
        PPeople = P + "People", PPeopleSpan = P + "PeopleSpan", PNoEdge = P + "NoEdge", POne = P + "One";
    public static string PCell(int k, int c) { return P + "Spot" + (k + 1) + (c == 0 ? "L" : "R"); }
    public static string PNeed(int k) { return P + "Need" + (k + 1); }
    public static IEnumerable<string> AnimatorOnlyParams()
    {
        for (int k = 0; k < Slabs; k++) { for (int c = 0; c < SlabCols; c++) yield return PCell(k, c); yield return PNeed(k); }
        yield return POne;
    }
    public static float PeopleDial(int people, int max) { return max <= 1 ? 0 : Mathf.Clamp01((people - 1f) / (max - 1f)); }
    public static float PeopleSpan01(int max) { return (Mathf.Clamp(max, 1, PeopleMaxLimit) - 1f) / (PeopleMaxLimit - 1f); }
    public const int ShowRange = 0, ShowNearest = 1, ShowMe = 2, ShowEveryone = 3, ShowDefault = ShowRange;

    public const string RigPath = "Rig", EyePath = "Rig/Eye", FramePath = "Rig/Eye/Frame", ScreenPath = "Rig/Eye/Frame/Screen",
        PivotPath = "Rig/Eye/Frame/CamPivot", HeadPivotPath = "Rig/Eye/Frame/HeadPivot",
        LevelPath = "LevelAnchor", LevelPitchPath = "LevelAnchor/LevelPitch", SensePath = "Sense";
    public static string CellName(int k, int c) { return "Spot " + (k + 1) + (c == 0 ? "L" : "R"); }
    public const string PScale = "ScaleFactor";
    public const float ScaleTop = 8f;
    public static readonly string[] CamSets = { "Me", "Me+World", "People", "People+World" };
    public static string CamName(string set, int eye) { return "Cam " + set + (eye == 0 ? "" : eye == 1 ? " L" : " R"); }
    public static IEnumerable<string> AllCamPaths()
    {
        foreach (var s in CamSets) for (int e = 0; e < 3; e++) yield return PivotPath + "/" + CamName(s, e);
    }

    static string F(float v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }
    public static float SizeAt(float t) { return Mathf.Lerp(SizeMin, SizeMax, t); }
    public static float FocalAt(float size) { return SensorH * MirrorDistance / (ScreenH * size); }
    public static float LensShiftAt(float size) { return (Ipd * 0.5f) / (ScreenW * size); }
    public static float FarFor(float radius) { return 2f * MirrorDistance + radius; }

    [MenuItem("Tools/VR Dance Mirror/Build package")]
    public static void BuildMenu() { var sb = new StringBuilder(); Build(sb); Debug.Log(sb.ToString()); }

    public static void BuildBatch()
    {
        var sb = new StringBuilder(); int code = 1;
        try { Build(sb); sb.AppendLine("BUILD OK"); code = 0; }
        catch (Exception e) { sb.AppendLine("ERROR " + e); }
        finally
        {
            var o = Environment.GetEnvironmentVariable("DM_OUT"); if (!string.IsNullOrEmpty(o)) File.WriteAllText(o, sb.ToString());
            Debug.Log(sb.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }

    public static void Build(StringBuilder log)
    {
        if (Folder.StartsWith("Packages/", StringComparison.Ordinal))
            throw new Exception(Product + " is installed as a package (" + Folder + "): its assets are already built. " +
                                "To repair it, remove " + Product + " in ALCOM or VCC and install it again.");
        var shader = Shader.Find(ShaderName);
        if (shader == null) throw new Exception("shader " + ShaderName + " missing (Assets/VRDanceMirror/Shaders)");
        AssetDatabase.DeleteAsset(Gen);
        AssetDatabase.DeleteAsset(PrefabPath);
        AssetDatabase.CreateFolder(Folder, "Generated");

        var rtL = MakeRt("VRDanceMirror Left (mono)"); var rtR = MakeRt("VRDanceMirror Right");
        var mat = new Material(shader) { name = "VRDanceMirror Screen" };
        mat.SetTexture("_MainTex", rtL); mat.SetTexture("_RightTex", rtR);
        mat.SetFloat("_Opacity", 1); mat.SetFloat("_SeeThrough", 0); mat.SetFloat("_Stereo", 0); mat.SetFloat("_FlipX", 1);
        AssetDatabase.CreateAsset(mat, Gen + "/VRDanceMirror Screen.mat");

        var root = new GameObject("VRDanceMirror");
        Child(root, CreditObject).SetActive(false);
        var rig = Child(root, "Rig");
        var rc = rig.AddComponent<VRCParentConstraint>();
        rc.IsActive = true; rc.Locked = true; rc.GlobalWeight = 1; rc.FreezeToWorld = false; rc.RebakeOffsetsWhenUnfrozen = false;
        rig.SetActive(false);
        var eye = Child(rig, "Eye");
        var frame = Child(eye, "Frame");
        frame.transform.localEulerAngles = new Vector3(Mathf.Lerp(PitchLow, PitchHigh, HeightDefault01), 0, 0);

        var screen = Child(frame, "Screen");
        screen.transform.localPosition = new Vector3(0, -ScreenDrop * ScreenH * SizeAt(SizeDefault01), MirrorDistance);
        screen.transform.localScale = new Vector3(ScreenW * SizeAt(SizeDefault01), ScreenH * SizeAt(SizeDefault01), 1);
        screen.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var mr = screen.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        var headPivot = Child(frame, "HeadPivot");
        var levelAnchor = Child(root, "LevelAnchor");
        var la = levelAnchor.AddComponent<VRCParentConstraint>();
        la.IsActive = true; la.Locked = true; la.GlobalWeight = 1;
        la.AffectsRotationX = false; la.AffectsRotationY = true; la.AffectsRotationZ = false;
        la.Sources.Add(new VRCConstraintSource { SourceTransform = eye.transform, Weight = 1 });
        levelAnchor.SetActive(false);
        var levelPitch = Child(levelAnchor, "LevelPitch");
        levelPitch.transform.localEulerAngles = frame.transform.localEulerAngles;
        var pivot = Child(frame, "CamPivot");
        var pp = pivot.AddComponent<VRCParentConstraint>();
        pp.IsActive = true; pp.Locked = true; pp.GlobalWeight = 1;
        pp.Sources.Add(new VRCConstraintSource { SourceTransform = headPivot.transform, Weight = 1 });
        pp.Sources.Add(new VRCConstraintSource { SourceTransform = levelPitch.transform, Weight = 0 });

        int meMask = 1 << LayerMirrorReflection;
        int peopleMask = meMask | (1 << LayerPlayer);
        int worldMask = WorldLayers.Aggregate(0, (m, l) => m | (1 << l));
        foreach (var set in CamSets)
            for (int e = 0; e < 3; e++)
            {
                var go = Child(pivot, CamName(set, e));
                float x = e == 0 ? 0 : (e == 1 ? -Ipd * 0.5f : Ipd * 0.5f);
                go.transform.localPosition = new Vector3(x, 0, 2f * MirrorDistance);
                go.transform.localEulerAngles = new Vector3(0, 180, 0);
                var cam = go.AddComponent<Camera>();
                int mask = set.StartsWith("Me") ? meMask : peopleMask;
                if (set.EndsWith("World")) mask |= worldMask;
                cam.cullingMask = mask;
                cam.clearFlags = set.EndsWith("World") ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.02f, 0.03f, 0f);
                cam.targetTexture = e == 2 ? rtR : rtL;
                cam.stereoTargetEye = StereoTargetEyeMask.None;
                cam.allowHDR = false; cam.allowMSAA = true; cam.useOcclusionCulling = true;
                cam.depth = -5; cam.renderingPath = RenderingPath.UsePlayerSettings;
                cam.usePhysicalProperties = true;
                cam.sensorSize = new Vector2(SensorW, SensorH);
                cam.gateFit = Camera.GateFitMode.Vertical;
                cam.focalLength = FocalAt(SizeAt(SizeDefault01));
                cam.lensShift = new Vector2(e == 0 ? 0 : (e == 1 ? -LensShiftAt(SizeAt(SizeDefault01)) : LensShiftAt(SizeAt(SizeDefault01))), -ScreenDrop);
                cam.nearClipPlane = MirrorDistance + NearPad;
                cam.farClipPlane = FarFor(RangeMin + RangeDefault01 * (RangeMax - RangeMin));
                cam.enabled = false;
            }

        var sense = Child(root, "Sense");
        var sc = sense.AddComponent<VRCParentConstraint>();
        sc.IsActive = true; sc.Locked = true; sc.GlobalWeight = 1;
        sc.AffectsRotationX = false; sc.AffectsRotationY = true; sc.AffectsRotationZ = false;
        sc.Sources.Add(new VRCConstraintSource { SourceTransform = eye.transform, Weight = 1 });
        sense.SetActive(false);
        for (int k = 0; k < Slabs; k++)
            for (int c = 0; c < SlabCols; c++)
                MakeSpot(sense, k, c, SlabCols);

        mat.SetFloat("_DebugSlabs", Slabs); mat.SetFloat("_Border", BorderWidth);

        var ctrl = BuildController(log);
        var menu = BuildMenu(log);
        var prms = BuildParams();
        var api = VfType("com.vrcfury.api.FuryComponents");
        var fc = api.GetMethod("CreateFullController").Invoke(null, new object[] { root });
        fc.GetType().GetMethod("AddController").Invoke(fc, new object[] { ctrl, VRCAvatarDescriptor.AnimLayerType.FX });
        fc.GetType().GetMethod("AddMenu").Invoke(fc, new object[] { menu, DefaultMenuPrefix });
        fc.GetType().GetMethod("AddParams").Invoke(fc, new object[] { prms });
        foreach (var p in prms.parameters) fc.GetType().GetMethod("AddGlobalParam").Invoke(fc, new object[] { p.name });
        foreach (var b in AnimatorOnlyParams()) fc.GetType().GetMethod("AddGlobalParam").Invoke(fc, new object[] { b });
        EditorUtility.SetDirty(mat);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
        Object.DestroyImmediate(root);
        if (!ok || prefab == null) throw new Exception("prefab save failed");
        AssetDatabase.SaveAssets();
        log.AppendLine(Row("PACKAGE", Credit, "version=" + Version, "prefab=" + PrefabPath, "cameras=" + CamSets.Length * 3,
            "rt=" + RtW + "x" + RtH + " msaa" + RtMsaa, "params=" + prms.parameters.Length + " (0 synced)"));
        log.AppendLine(Row("GEOMETRY", "mirror=" + F(MirrorDistance) + "m", "screen=" + F(ScreenW) + "x" + F(ScreenH),
            "focal@1=" + F(FocalAt(1)) + "mm", "near=" + F(MirrorDistance + NearPad), "pitch default=" + F(Mathf.Lerp(PitchLow, PitchHigh, HeightDefault01))));
    }

     public static VRCContactReceiver MakeSpot(GameObject sense, int k, int c, int cols)
    {
        var go = Child(sense, cols == 1 ? "Spot " + (k + 1) : CellName(k, c));
        var rcv = go.AddComponent<VRCContactReceiver>();
        float hw = SlabHalfWidth(k), w = 2f * hw / cols;
        rcv.shapeType = ContactBase.ShapeType.Capsule; rcv.radius = SlabRadius; rcv.height = w + SlabRadius;
        rcv.position = new Vector3(-hw + w * (c + 0.5f), -SenseDrop, -SlabCenter(k));
        rcv.rotation = Quaternion.Euler(0, 0, 90);
        rcv.allowSelf = false; rcv.allowOthers = true; rcv.localOnly = true;
        rcv.receiverType = ContactReceiver.ReceiverType.Constant; rcv.parameter = PCell(k, c);
        rcv.collisionTags = new List<string> { "Head", "Torso" };
        return rcv;
    }

    static RenderTexture MakeRt(string name)
    {
        var rt = new RenderTexture(RtW, RtH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        { name = name, antiAliasing = RtMsaa, useMipMap = false, autoGenerateMips = false, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        AssetDatabase.CreateAsset(rt, Gen + "/" + name + ".renderTexture");
        return rt;
    }

    static GameObject Child(GameObject parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        return go;
    }

    static AnimationClip Clip(string name, Action<AnimationClip> fill)
    {
        var c = new AnimationClip { name = name };
        fill(c);
        AssetDatabase.CreateAsset(c, Gen + "/" + name + ".anim");
        return c;
    }
    static void K(AnimationClip c, string path, Type t, string prop, float v) { c.SetCurve(path, t, prop, AnimationCurve.Constant(0, 0, v)); }

    static AnimatorState State(AnimatorStateMachine sm, string name, Motion m, Vector3 pos)
    {
        var s = sm.AddState(name, pos);
        s.motion = m; s.writeDefaultValues = false;
        return s;
    }
    static AnimatorStateTransition AnyTo(AnimatorStateMachine sm, AnimatorState to)
    {
        var t = sm.AddAnyStateTransition(to);
        t.hasExitTime = false; t.duration = 0; t.canTransitionToSelf = false;
        return t;
    }
    static AnimatorStateTransition To(AnimatorState from, AnimatorState to)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false; t.duration = 0;
        return t;
    }
    static AnimatorControllerLayer NewLayer(AnimatorController ctrl, string name)
    {
        var sm = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(sm, ctrl);
        var layer = new AnimatorControllerLayer { name = name, defaultWeight = 1, stateMachine = sm };
        ctrl.AddLayer(layer);
        return layer;
    }
    static BlendTree Tree1D(AnimatorController ctrl, string name, string param, IEnumerable<KeyValuePair<float, Motion>> children)
    {
        var bt = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = param, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(bt, ctrl);
        foreach (var kv in children) bt.AddChild(kv.Value, kv.Key);
        return bt;
    }
    static BlendTree Tree2D(AnimatorController ctrl, string name, string px, string py, IEnumerable<KeyValuePair<Vector2, Motion>> children)
    {
        var bt = new BlendTree { name = name, blendType = BlendTreeType.FreeformCartesian2D, blendParameter = px, blendParameterY = py, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(bt, ctrl);
        foreach (var kv in children) bt.AddChild(kv.Value, kv.Key);
        return bt;
    }

    static AnimatorController BuildController(StringBuilder log)
    {
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(Gen + "/VRDanceMirror FX.controller");
        ctrl.RemoveLayer(0);
        Action<string, AnimatorControllerParameterType, float> par = (n, t, d) =>
        {
            var p = new AnimatorControllerParameter { name = n, type = t };
            if (t == AnimatorControllerParameterType.Float) p.defaultFloat = d;
            if (t == AnimatorControllerParameterType.Int) p.defaultInt = (int)d;
            if (t == AnimatorControllerParameterType.Bool) p.defaultBool = d > 0.5f;
            ctrl.AddParameter(p);
        };
        par("IsLocal", AnimatorControllerParameterType.Bool, 0);
        par(POn, AnimatorControllerParameterType.Bool, 0);
        par(PShow, AnimatorControllerParameterType.Int, ShowDefault);
        par(PRange, AnimatorControllerParameterType.Float, RangeDefault01);
        par(PSize, AnimatorControllerParameterType.Float, SizeDefault01);
        par(PHeight, AnimatorControllerParameterType.Float, HeightDefault01);
        par(POpacity, AnimatorControllerParameterType.Float, 1);
        par(PWorld, AnimatorControllerParameterType.Bool, 0);
        par(PSeeThrough, AnimatorControllerParameterType.Bool, 0);
        par(PStereo, AnimatorControllerParameterType.Bool, 0);
        par(PLevel, AnimatorControllerParameterType.Bool, 0);
        par(PPin, AnimatorControllerParameterType.Bool, 0);
        for (int k = 0; k < Slabs; k++) { for (int c = 0; c < SlabCols; c++) par(PCell(k, c), AnimatorControllerParameterType.Float, 0); par(PNeed(k), AnimatorControllerParameterType.Float, 0); }
        par(POne, AnimatorControllerParameterType.Float, 1);
        par(PPeople, AnimatorControllerParameterType.Float, PeopleDial(PeopleDefault, PeopleMaxDefault));
        par(PPeopleSpan, AnimatorControllerParameterType.Float, PeopleSpan01(PeopleMaxDefault));
        par(PDebug, AnimatorControllerParameterType.Bool, 0);
        par(PNoEdge, AnimatorControllerParameterType.Bool, 0);
        par(PLowRes, AnimatorControllerParameterType.Bool, 0);
        par(PScale, AnimatorControllerParameterType.Float, 1);

        var camPaths = AllCamPaths().ToList();

        {
            var l = NewLayer(ctrl, "VRDanceMirror Visible"); var sm = l.stateMachine;
            Action<AnimationClip, float> vis = (c, v) =>
            {
                K(c, RigPath, typeof(GameObject), "m_IsActive", v);
                K(c, SensePath, typeof(GameObject), "m_IsActive", v);
            };
            var off = State(sm, "Off", Clip("DM Rig off", c => vis(c, 0)), new Vector3(300, 0));
            var on = State(sm, "On", Clip("DM Rig on", c => vis(c, 1)), new Vector3(300, 100));
            sm.defaultState = off;
            var t = To(off, on); t.AddCondition(AnimatorConditionMode.If, 0, "IsLocal"); t.AddCondition(AnimatorConditionMode.If, 0, POn);
            To(on, off).AddCondition(AnimatorConditionMode.IfNot, 0, POn);
            To(on, off).AddCondition(AnimatorConditionMode.IfNot, 0, "IsLocal");
        }

        {
            var l = NewLayer(ctrl, "VRDanceMirror Cameras"); var sm = l.stateMachine;
            AnimatorState first = null; int row = 0;
            foreach (bool me in new[] { true, false })
                foreach (bool world in new[] { false, true })
                    foreach (bool stereo in new[] { false, true })
                    {
                        string set = (me ? "Me" : "People") + (world ? "+World" : "");
                        string name = set + (stereo ? " stereo" : " mono");
                        var clip = Clip("DM Cams " + name.Replace("+", " plus "), c =>
                        {
                            foreach (var s in CamSets)
                                for (int e = 0; e < 3; e++)
                                {
                                    bool onCam = s == set && (stereo ? e > 0 : e == 0);
                                    K(c, PivotPath + "/" + CamName(s, e), typeof(Camera), "m_Enabled", onCam ? 1 : 0);
                                }
                            K(c, ScreenPath, typeof(MeshRenderer), "material._Stereo", stereo ? 1 : 0);
                        });
                        var st = State(sm, name, clip, new Vector3(300, 60 * row++));
                        if (first == null) first = st;
                        var t = AnyTo(sm, st);
                        t.AddCondition(me ? AnimatorConditionMode.Equals : AnimatorConditionMode.NotEqual, ShowMe, PShow);
                        t.AddCondition(world ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, PWorld);
                        t.AddCondition(stereo ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, PStereo);
                        if (!me && !world && !stereo) sm.defaultState = st;
                    }
        }

        {
            var l = NewLayer(ctrl, "VRDanceMirror Radius"); var sm = l.stateMachine;
            Func<string, float, float, int, AnimationClip> far = (n, f, k, bin) => Clip("DM Far " + n + " x" + F(k), c =>
            {
                foreach (var p in camPaths) { K(c, p, typeof(Camera), "far clip plane", f * k); K(c, p, typeof(Camera), "near clip plane", (MirrorDistance + NearPad) * k); }
                K(c, ScreenPath, typeof(MeshRenderer), "material._DebugBin", bin);
            });
            Func<string, Func<float, Motion>, Motion> scaled = (n, make) => Tree1D(ctrl, n + " (scale)", PScale, new[] {
                new KeyValuePair<float, Motion>(0, make(0)), new KeyValuePair<float, Motion>(ScaleTop, make(ScaleTop)) });
            var me = State(sm, "Me only", scaled("Me only", k => far("me only", FarFor(MeOnlyRadius), k, 0)), new Vector3(300, 0));
            var nearest = new AnimatorState[Slabs + 1];
            for (int s = 0; s <= Slabs; s++)
            {
                string nm = s < Slabs ? "nearest slab" + (s + 1) : "nearest too few";
                int ss = s;
                nearest[s] = State(sm, s < Slabs ? "Nearest slab " + (s + 1) : "Nearest too few",
                    scaled(nm, k => far(nm, SlabFar(Mathf.Min(ss, Slabs - 1)), k, ss + 1)), new Vector3(560, 60 * s));
                var t = AnyTo(sm, nearest[s]);
                t.AddCondition(AnimatorConditionMode.Equals, ShowNearest, PShow);
                if (s < Slabs) t.AddCondition(AnimatorConditionMode.Greater, -0.5f, PNeed(s));
                if (s > 0) t.AddCondition(AnimatorConditionMode.Less, -0.5f, PNeed(s - 1));
            }
            var range = State(sm, "Range", scaled("Range", k => Tree1D(ctrl, "Range x" + F(k), PRange, new[] {
                new KeyValuePair<float, Motion>(0, far("range 0", FarFor(RangeMin), k, 0)),
                new KeyValuePair<float, Motion>(1, far("range 1", FarFor(RangeMax), k, 0)) })), new Vector3(300, 120));
            var every = State(sm, "Everyone", scaled("Everyone", k => far("everyone", EveryoneFar, k, 0)), new Vector3(300, 180));
            sm.defaultState = range;
            AnyTo(sm, me).AddCondition(AnimatorConditionMode.Equals, ShowMe, PShow);
            AnyTo(sm, range).AddCondition(AnimatorConditionMode.Equals, ShowRange, PShow);
            AnyTo(sm, every).AddCondition(AnimatorConditionMode.Equals, ShowEveryone, PShow);
        }

        {
            var l = NewLayer(ctrl, "VRDanceMirror Count"); var sm = l.stateMachine;
            var dt = new BlendTree { name = "Count", blendType = BlendTreeType.Direct, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(dt, ctrl);
            dt.AddChild(Clip("DM Count base", c =>
            {
                for (int k = 0; k < Slabs; k++) K(c, "", typeof(Animator), PNeed(k), -1);
                K(c, ScreenPath, typeof(MeshRenderer), "material._DebugN", 1); K(c, ScreenPath, typeof(MeshRenderer), "material._DebugCount", 0);
            }));
            float spanTop = PeopleMaxLimit - 1;
            dt.AddChild(Tree1D(ctrl, "Count people x span", PPeopleSpan, new[] {
                new KeyValuePair<float, Motion>(0, Clip("DM Count span 0", c => { for (int k = 0; k < Slabs; k++) K(c, "", typeof(Animator), PNeed(k), 0); K(c, ScreenPath, typeof(MeshRenderer), "material._DebugN", 0); K(c, ScreenPath, typeof(MeshRenderer), "material._DebugCount", 0); })),
                new KeyValuePair<float, Motion>(1, Clip("DM Count span top", c => { for (int k = 0; k < Slabs; k++) K(c, "", typeof(Animator), PNeed(k), -spanTop); K(c, ScreenPath, typeof(MeshRenderer), "material._DebugN", spanTop); K(c, ScreenPath, typeof(MeshRenderer), "material._DebugCount", 0); })) }));
            for (int k = 0; k < Slabs; k++)
                for (int cc = 0; cc < SlabCols; cc++)
                {
                    int kk = k;
                    dt.AddChild(Clip("DM Count spot " + (k + 1) + (cc == 0 ? "L" : "R"), c =>
                    {
                        for (int j = 0; j < Slabs; j++) K(c, "", typeof(Animator), PNeed(j), j >= kk ? 1 : 0);
                        K(c, ScreenPath, typeof(MeshRenderer), "material._DebugCount", 1); K(c, ScreenPath, typeof(MeshRenderer), "material._DebugN", 0);
                    }));
                }
            var ch = dt.children;
            ch[0].directBlendParameter = POne; ch[1].directBlendParameter = PPeople;
            int ci = 2;
            for (int k = 0; k < Slabs; k++) for (int cc = 0; cc < SlabCols; cc++) ch[ci++].directBlendParameter = PCell(k, cc);
            dt.children = ch;
            sm.defaultState = State(sm, "Count", dt, new Vector3(300, 0));
            sm.defaultState.writeDefaultValues = true;
        }

        {
            var l = NewLayer(ctrl, "VRDanceMirror Size"); var sm = l.stateMachine;
            var pts = new List<KeyValuePair<float, Motion>>();
            for (int i = 0; i <= 6; i++)
            {
                float t01 = i / 6f, s = SizeAt(t01);
                pts.Add(new KeyValuePair<float, Motion>(t01, Clip("DM Size " + i, c =>
                {
                    K(c, ScreenPath, typeof(Transform), "m_LocalScale.x", ScreenW * s);
                    K(c, ScreenPath, typeof(Transform), "m_LocalScale.y", ScreenH * s);
                    K(c, ScreenPath, typeof(Transform), "m_LocalScale.z", 1);
                    K(c, ScreenPath, typeof(Transform), "m_LocalPosition.x", 0);
                    K(c, ScreenPath, typeof(Transform), "m_LocalPosition.y", -ScreenDrop * ScreenH * s);
                    K(c, ScreenPath, typeof(Transform), "m_LocalPosition.z", MirrorDistance);
                    foreach (var set in CamSets)
                        for (int e = 0; e < 3; e++)
                        {
                            string p = PivotPath + "/" + CamName(set, e);
                            K(c, p, typeof(Camera), "m_FocalLength", FocalAt(s));
                            K(c, p, typeof(Camera), "m_LensShift.x", e == 0 ? 0 : (e == 1 ? -LensShiftAt(s) : LensShiftAt(s)));
                            K(c, p, typeof(Camera), "m_LensShift.y", -ScreenDrop);
                        }
                })));
            }
            sm.defaultState = State(sm, "Size", Tree1D(ctrl, "Size", PSize, pts), new Vector3(300, 0));
        }

        {
            var l = NewLayer(ctrl, "VRDanceMirror Height"); var sm = l.stateMachine;
            Func<string, float, AnimationClip> pitch = (n, deg) => Clip("DM Height " + n, c =>
            {
                K(c, FramePath, typeof(Transform), "localEulerAnglesRaw.x", deg);
                K(c, FramePath, typeof(Transform), "localEulerAnglesRaw.y", 0);
                K(c, FramePath, typeof(Transform), "localEulerAnglesRaw.z", 0);
                K(c, LevelPitchPath, typeof(Transform), "localEulerAnglesRaw.x", deg);
                K(c, LevelPitchPath, typeof(Transform), "localEulerAnglesRaw.y", 0);
                K(c, LevelPitchPath, typeof(Transform), "localEulerAnglesRaw.z", 0);
            });
            sm.defaultState = State(sm, "Height", Tree1D(ctrl, "Height", PHeight, new[] {
                new KeyValuePair<float, Motion>(0, pitch("low", PitchLow)), new KeyValuePair<float, Motion>(1, pitch("high", PitchHigh)) }), new Vector3(300, 0));
        }

        {
            var l = NewLayer(ctrl, "VRDanceMirror Opacity"); var sm = l.stateMachine;
            Func<string, float, AnimationClip> op = (n, v) => Clip("DM Opacity " + n, c => K(c, ScreenPath, typeof(MeshRenderer), "material._Opacity", v));
            sm.defaultState = State(sm, "Opacity", Tree1D(ctrl, "Opacity", POpacity, new[] {
                new KeyValuePair<float, Motion>(0, op("min", 0.15f)), new KeyValuePair<float, Motion>(1, op("max", 1f)) }), new Vector3(300, 0));
        }

        Action<string, string, string, Type, string, float, float> option = (layerName, param, path, type, prop, offV, onV) =>
        {
            var l = NewLayer(ctrl, "VRDanceMirror " + layerName); var sm = l.stateMachine;
            var off = State(sm, layerName + " off", Clip("DM " + layerName + " off", c => K(c, path, type, prop, offV)), new Vector3(300, 0));
            var on = State(sm, layerName + " on", Clip("DM " + layerName + " on", c => K(c, path, type, prop, onV)), new Vector3(300, 100));
            sm.defaultState = off;
            To(off, on).AddCondition(AnimatorConditionMode.If, 0, param);
            To(on, off).AddCondition(AnimatorConditionMode.IfNot, 0, param);
        };
        option("SeeThrough", PSeeThrough, ScreenPath, typeof(MeshRenderer), "material._SeeThrough", 0, 1);
        option("Edge", PNoEdge, ScreenPath, typeof(MeshRenderer), "material._Border", BorderWidth, 0);
        {
            var l = NewLayer(ctrl, "VRDanceMirror Debug"); var sm = l.stateMachine;
            Func<string, bool, AnimationClip> dbg = (n, on) => Clip("DM Debug " + n, c =>
            {
                foreach (var cp in camPaths)
                {
                    K(c, cp, typeof(Camera), "m_BackGroundColor.r", on ? 1f : 0.02f); K(c, cp, typeof(Camera), "m_BackGroundColor.g", on ? 0f : 0.02f);
                    K(c, cp, typeof(Camera), "m_BackGroundColor.b", on ? 1f : 0.03f); K(c, cp, typeof(Camera), "m_BackGroundColor.a", on ? 1f : 0f);
                }
                K(c, ScreenPath, typeof(MeshRenderer), "material._Debug", on ? 1 : 0);
            });
            var off = State(sm, "Debug off", dbg("off", false), new Vector3(300, 0));
            var onS = State(sm, "Debug on", dbg("on", true), new Vector3(300, 100));
            sm.defaultState = off;
            To(off, onS).AddCondition(AnimatorConditionMode.If, 0, PDebug);
            To(onS, off).AddCondition(AnimatorConditionMode.IfNot, 0, PDebug);
        }
        {
            var l = NewLayer(ctrl, "VRDanceMirror LowRes"); var sm = l.stateMachine;
            Func<string, float, AnimationClip> lr = (n, f) => Clip("DM LowRes " + n, c =>
            {
                foreach (var cp in camPaths) { K(c, cp, typeof(Camera), "m_NormalizedViewPortRect.width", f); K(c, cp, typeof(Camera), "m_NormalizedViewPortRect.height", f); }
                K(c, ScreenPath, typeof(MeshRenderer), "material._UVScale", f);
            });
            var off = State(sm, "LowRes off", lr("off", 1f), new Vector3(300, 0));
            var onS = State(sm, "LowRes on", lr("on", LowResScale), new Vector3(300, 100));
            sm.defaultState = off;
            To(off, onS).AddCondition(AnimatorConditionMode.If, 0, PLowRes);
            To(onS, off).AddCondition(AnimatorConditionMode.IfNot, 0, PLowRes);
        }
        option("Pin", PPin, RigPath, typeof(VRCParentConstraint), "FreezeToWorld", 0, 1);
        {
            var l = NewLayer(ctrl, "VRDanceMirror Level"); var sm = l.stateMachine;
            Func<string, bool, AnimationClip> lv = (n, on) => Clip("DM Level " + n, c =>
            {
                K(c, LevelPath, typeof(GameObject), "m_IsActive", on ? 1 : 0);
                K(c, PivotPath, typeof(VRCParentConstraint), "Sources.source0.Weight", on ? 0 : 1);
                K(c, PivotPath, typeof(VRCParentConstraint), "Sources.source1.Weight", on ? 1 : 0);
            });
            var off = State(sm, "Level off", lv("off", false), new Vector3(300, 0));
            var onS = State(sm, "Level on", lv("on", true), new Vector3(300, 100));
            sm.defaultState = off;
            var t = To(off, onS); t.AddCondition(AnimatorConditionMode.If, 0, PLevel); t.AddCondition(AnimatorConditionMode.If, 0, POn); t.AddCondition(AnimatorConditionMode.If, 0, "IsLocal");
            To(onS, off).AddCondition(AnimatorConditionMode.IfNot, 0, PLevel);
            To(onS, off).AddCondition(AnimatorConditionMode.IfNot, 0, POn);
            To(onS, off).AddCondition(AnimatorConditionMode.IfNot, 0, "IsLocal");
        }

        EditorUtility.SetDirty(ctrl);
        log.AppendLine(Row("CONTROLLER", Gen + "/VRDanceMirror FX.controller", "layers=" + string.Join(" | ", ctrl.layers.Select(x => x.name)), "WD off"));
        return ctrl;
    }

    static VRCExpressionsMenu.Control Toggle(string name, string param, float value = 1)
    { return new VRCExpressionsMenu.Control { name = name, type = VRCExpressionsMenu.Control.ControlType.Toggle, parameter = new VRCExpressionsMenu.Control.Parameter { name = param }, value = value }; }
    static VRCExpressionsMenu.Control Radial(string name, string param)
    {
        return new VRCExpressionsMenu.Control { name = name, type = VRCExpressionsMenu.Control.ControlType.RadialPuppet,
            subParameters = new[] { new VRCExpressionsMenu.Control.Parameter { name = param } } };
    }
    static VRCExpressionsMenu.Control Sub(string name, VRCExpressionsMenu menu)
    { return new VRCExpressionsMenu.Control { name = name, type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = menu }; }
    static VRCExpressionsMenu Menu(string file, params VRCExpressionsMenu.Control[] controls)
    {
        var m = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
        m.controls = controls.ToList();
        AssetDatabase.CreateAsset(m, Gen + "/" + file + ".asset");
        return m;
    }

    static VRCExpressionsMenu BuildMenu(StringBuilder log)
    {
        var show = Menu("VRDanceMirror Menu Show",
            Toggle("Within range", PShow, ShowRange), Toggle("Nearest people", PShow, ShowNearest),
            Toggle("Only me", PShow, ShowMe), Toggle("Everyone", PShow, ShowEveryone), Radial("How many people", PPeople));
        var options = Menu("VRDanceMirror Menu Options",
            Toggle("World background", PWorld), Toggle("See-through", PSeeThrough), Toggle("Stereo 3D", PStereo),
            Toggle("Level camera", PLevel), Toggle("Pin in place", PPin), Toggle("Low res (faster)", PLowRes), Toggle("Hide edge", PNoEdge), Toggle("Debug view", PDebug));
        var root = Menu("VRDanceMirror Menu",
            Toggle("Mirror", POn), Sub("Show", show), Radial("Range", PRange), Radial("Size", PSize),
            Radial("Height", PHeight), Radial("Opacity", POpacity), Sub("Options", options));
        log.AppendLine(Row("MENU", "Mirror | Show/{" + string.Join(", ", show.controls.Select(c => c.name)) + "} | Range | Size | Height | Opacity | Options/{" + string.Join(", ", options.controls.Select(c => c.name)) + "}"));
        return root;
    }

    static VRCExpressionParameters BuildParams()
    {
        var p = ScriptableObject.CreateInstance<VRCExpressionParameters>();
        Func<string, VRCExpressionParameters.ValueType, float, bool, VRCExpressionParameters.Parameter> mk = (n, t, d, saved) =>
            new VRCExpressionParameters.Parameter { name = n, valueType = t, defaultValue = d, saved = saved, networkSynced = false };
        var B = VRCExpressionParameters.ValueType.Bool; var I = VRCExpressionParameters.ValueType.Int; var Fl = VRCExpressionParameters.ValueType.Float;
        var list = new List<VRCExpressionParameters.Parameter> {
            mk(POn, B, 0, false), mk(PShow, I, ShowDefault, true), mk(PRange, Fl, RangeDefault01, true), mk(PSize, Fl, SizeDefault01, true),
            mk(PHeight, Fl, HeightDefault01, true), mk(POpacity, Fl, 1, true), mk(PWorld, B, 0, true), mk(PSeeThrough, B, 0, true),
            mk(PStereo, B, 0, true), mk(PLevel, B, 0, true), mk(PPin, B, 0, false), mk(PLowRes, B, 0, true), mk(PNoEdge, B, 0, true) };
        list.Insert(12, mk(PDebug, B, 0, false));
        list.Insert(13, mk(PPeople, Fl, PeopleDial(PeopleDefault, PeopleMaxDefault), true));
        list.Add(mk(PPeopleSpan, Fl, PeopleSpan01(PeopleMaxDefault), false));
        p.parameters = list.ToArray();
        AssetDatabase.CreateAsset(p, Gen + "/VRDanceMirror Parameters.asset");
        return p;
    }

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
        public int Receivers() { return SideBySide ? Slabs * SlabCols : Slabs; }
    }

    [MenuItem("Tools/VR Dance Mirror/Install on selected avatar...")]
    public static void InstallMenu() { VRDanceMirrorInstallWindow.Open(); }

    public static GameObject Install(GameObject avatarRoot, string menuPrefix, StringBuilder log)
    { return Install(avatarRoot, new Settings { MenuPrefix = menuPrefix }, log); }

     public static GameObject Install(GameObject avatarRoot, Settings set, StringBuilder log)
    {
        string menuPrefix = set.MenuPrefix;
        set.PeopleMax = Mathf.Clamp(set.PeopleMax, 2, PeopleMaxLimit); set.People = Mathf.Clamp(set.People, 1, set.PeopleMax);
        var desc = avatarRoot.GetComponent<VRCAvatarDescriptor>();
        if (desc == null) throw new Exception("no VRCAvatarDescriptor on " + avatarRoot.name);
        var anim = avatarRoot.GetComponent<Animator>();
        var head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
        if (head == null) throw new Exception("humanoid Head bone not found on " + avatarRoot.name);
        var old = avatarRoot.transform.Find("VRDanceMirror");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) throw new Exception("build the package first (" + PrefabPath + ")");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, avatarRoot.transform);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = "VRDanceMirror";
        go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
        go.transform.SetAsLastSibling();

        var rig = go.transform.Find(RigPath);
        var pc = rig.GetComponent<VRCParentConstraint>();
        pc.Sources.Clear();
        pc.Sources.Add(new VRCConstraintSource { SourceTransform = head, Weight = 1, ParentPositionOffset = Vector3.zero, ParentRotationOffset = Vector3.zero });
        pc.IsActive = true; pc.Locked = true;
        EditorUtility.SetDirty(pc);

        Vector3 view = avatarRoot.transform.TransformPoint(desc.ViewPosition);
        var eye = go.transform.Find(EyePath);
        float s = rig.lossyScale.x;
        eye.localPosition = Quaternion.Inverse(head.rotation) * (view - head.position) / s;
        eye.localRotation = Quaternion.Inverse(head.rotation) * avatarRoot.transform.rotation;
        EditorUtility.SetDirty(eye);

        SetMenuPrefix(go, menuPrefix);

        var sense = go.transform.Find(SensePath);
        if (!set.SideBySide)
            for (int k = 0; k < Slabs; k++)
            {
                for (int c = 0; c < SlabCols; c++) { var t = sense.Find(CellName(k, c)); if (t != null) Object.DestroyImmediate(t.gameObject); }
                MakeSpot(sense.gameObject, k, 0, 1);
            }

        string safe = new string(avatarRoot.name.Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' ? ch : '_').ToArray());
        string hierarchy = avatarRoot.transform.name;
        for (var up = avatarRoot.transform.parent; up != null; up = up.parent) hierarchy = up.name + "/" + hierarchy;
        string key = Hash128.Compute(avatarRoot.scene.path + "|" + hierarchy).ToString().Substring(0, 8);
        string fileName = safe + " " + key + " Parameters.asset";

        string prmsNote = "package defaults";
        if (!set.IsPackageDefault())
        {
            var src = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(Gen + "/VRDanceMirror Parameters.asset");
            var copy = Object.Instantiate(src);
            foreach (var p in copy.parameters)
            {
                if (p.name == PShow) p.defaultValue = set.StartShow;
                if (p.name == PPeople) p.defaultValue = PeopleDial(set.People, set.PeopleMax);
                if (p.name == PPeopleSpan) p.defaultValue = PeopleSpan01(set.PeopleMax);
                if (p.name == PNoEdge) p.defaultValue = set.HideEdge ? 1 : 0;
            }
            if (!AssetDatabase.IsValidFolder(InstalledFolder)) AssetDatabase.CreateFolder("Assets", Path.GetFileName(InstalledFolder));
            string path = InstalledFolder + "/" + fileName;
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(copy, path);
            AssetDatabase.SaveAssets();
            SwapParams(go, src, copy, path);
            prmsNote = path;
        }

        log.AppendLine(Row("INSTALL", avatarRoot.name, "head=" + AnimationUtility.CalculateTransformPath(head, avatarRoot.transform),
            "eyeLocal=" + eye.localPosition.ToString("F4"), "eyeRot=" + eye.localEulerAngles.ToString("F1"), "menu=" + menuPrefix,
            "start=" + set.StartShow, "people=" + set.People + " of 1.." + set.PeopleMax, "spots=" + set.Receivers(), "hideEdge=" + set.HideEdge, "params=" + prmsNote));
        return go;
    }

    static void SwapParams(GameObject fcObject, Object from, Object to, string toPath)
    {
        int n = 0;
        string guid = AssetDatabase.AssetPathToGUID(toPath);
        foreach (var mb in fcObject.GetComponents<MonoBehaviour>().Where(m => m != null && m.GetType().FullName.StartsWith("VF.")))
        {
            var so = new SerializedObject(mb);
            var it = so.GetIterator();
            var hits = new List<string>();
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.name == "objRef" && it.objectReferenceValue == from) hits.Add(it.propertyPath);
            foreach (var h in hits)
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
        if (n != 1) throw new Exception("expected one parameters reference on the Full Controller, found " + n);
    }

    public static void SetMenuPrefix(GameObject fcObject, string prefix)
    {
        foreach (var mb in fcObject.GetComponents<MonoBehaviour>().Where(m => m != null && m.GetType().FullName.StartsWith("VF.")))
        {
            var so = new SerializedObject(mb);
            var it = so.GetIterator(); int n = 0;
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.String && it.name == "prefix" && it.propertyPath.Contains("menus")) { it.stringValue = prefix; n++; }
            so.ApplyModifiedPropertiesWithoutUndo();
            if (n == 0) throw new Exception("menu prefix field not found on the Full Controller");
        }
    }

    public static void ExportBatch()
    {
        int code = 1;
        try
        {
            var outFile = Environment.GetEnvironmentVariable("DM_OUT");
            if (string.IsNullOrEmpty(outFile)) outFile = "VRDanceMirror-" + Version + ".unitypackage";
            var paths = AssetDatabase.FindAssets("", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.StartsWith(Folder + "/Dev") && !p.StartsWith(Folder + "/Installed")).Distinct().OrderBy(p => p).ToList();
            paths.Add(Folder);
            AssetDatabase.ExportPackage(paths.ToArray(), outFile, ExportPackageOptions.Default);
            File.WriteAllText(outFile + ".txt", "VR Dance Mirror " + Version + "\n" + string.Join("\n", paths));
            code = File.Exists(outFile) ? 0 : 1;
        }
        catch (Exception e) { Debug.LogException(e); }
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    internal static Type VfType(string full)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) { var t = asm.GetType(full); if (t != null) return t; }
        throw new Exception("type not found " + full + " (is VRCFury installed?)");
    }
    public static string Row(params string[] cells) { return string.Join("\t", cells); }
}
