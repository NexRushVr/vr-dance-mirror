// VR Dance Mirror by NexRush (x.com/nexrushvr). Copyright 2026 NexRush. Apache License 2.0, see LICENSE.txt and NOTICE.txt.
Shader "VRDanceMirror/Screen"
{
    Properties
    {
        _MainTex ("Mirror (left / mono)", 2D) = "black" {}
        _RightTex ("Mirror right eye", 2D) = "black" {}
        [Toggle] _Stereo ("Stereo (per-eye textures)", Float) = 0
        _Opacity ("Opacity", Range(0, 1)) = 1
        [Toggle] _SeeThrough ("See-through background", Float) = 0
        _AlphaBoost ("See-through alpha boost", Range(1, 8)) = 3
        [Toggle] _FlipX ("Flip left/right (mirror)", Float) = 1
        _BorderColor ("Border colour", Color) = (0.75, 0.55, 1, 1)
        _Border ("Border width (UV)", Range(0, 0.05)) = 0.006
        _EdgeFade ("Edge fade (UV)", Range(0, 0.2)) = 0.0
        _Brightness ("Brightness", Range(0.25, 2)) = 1
        [Toggle] _HideFromCameras ("Hide in VRChat cameras + mirrors", Float) = 1
        _UVScale ("Rendered corner of the texture (low res)", Range(0.25, 1)) = 1
        [Toggle] _Debug ("Debug strip", Float) = 0
        _DebugBin ("Nearest slab the cut sits behind (0 not Nearest, 1..slabs, slabs+1 too few)", Float) = 0
        _DebugSlabs ("Slab count", Float) = 7
        _DebugN ("How many people (N)", Float) = 1
        _DebugCount ("Occupied spots counted", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+50" "RenderType" = "Transparent" "IgnoreProjector" = "True" "VRCFallback" = "Hidden" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex, _RightTex;
            float _Stereo, _Opacity, _SeeThrough, _AlphaBoost, _FlipX, _Border, _EdgeFade, _Brightness;
            float4 _BorderColor;
            float _HideFromCameras, _UVScale, _Debug, _DebugBin, _DebugSlabs, _DebugN, _DebugCount;
            float _VRChatMirrorMode, _VRChatCameraMode;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                if (_HideFromCameras > 0.5 && (_VRChatMirrorMode > 0.5 || _VRChatCameraMode > 0.5)) o.pos = float4(0, 0, 0, 1);
                o.uv = v.uv;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.uv;
                float2 suv = float2(_FlipX > 0.5 ? 1 - uv.x : uv.x, uv.y) * _UVScale;
                float4 c = tex2D(_MainTex, suv);
                #if defined(UNITY_SINGLE_PASS_STEREO) || defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                    if (_Stereo > 0.5 && unity_StereoEyeIndex == 1) c = tex2D(_RightTex, suv);
                #endif
                c.rgb *= _Brightness;
                float a = _SeeThrough > 0.5 ? saturate(c.a * _AlphaBoost) : 1;
                float2 d = min(uv, 1 - uv);
                float edge = min(d.x, d.y);
                if (_EdgeFade > 0) a *= saturate(edge / _EdgeFade);
                float4 col = float4(c.rgb, a);
                if (_Border > 0.0001 && edge < _Border) col = float4(_BorderColor.rgb, _BorderColor.a);
                if (_Debug > 0.5 && uv.x < 0.06)
                {
                    float3 bc = _DebugBin < 0.5 ? float3(0.2, 0.4, 1) : _DebugBin > _DebugSlabs + 0.5 ? float3(0.5, 0.5, 0.5)
                              : lerp(float3(0.1, 1, 0.2), float3(1, 0.15, 0.1), saturate((_DebugBin - 1) / max(_DebugSlabs - 1, 1)));
                    col = float4(bc, 1);
                    float row = (uv.y - 0.03) / 0.065;
                    float i = floor(row);
                    if (uv.y > 0.03 && frac(row) < 0.75 && uv.x > 0.012 && uv.x < 0.048)
                    {
                        if (i < floor(_DebugCount + 0.5)) col.rgb = float3(1, 1, 1);
                        else if (i < floor(_DebugN + 0.5)) col.rgb = float3(0.05, 0.05, 0.05);
                    }
                }
                col.a *= _Opacity;
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
