// Cartoon look: two-step shadows, a bright rim and an optional dark outline.
Shader "Dino Blast-Off/Toon"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (1,1,1,1)
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        _Cutoff ("Cutoff", Range(0,1)) = 0
        _Shade ("Shadow tint", Color) = (0.56,0.52,0.78,1)
        _Rim ("Rim light", Range(0,1)) = 0.25
        _Gloss ("Gloss", Range(0,1)) = 0
        [HDR] _EmissionColor ("Glow", Color) = (0,0,0,1)
        _Outline ("Outline width", Float) = 0.05
        _OutlineColor ("Outline colour", Color) = (0.2,0.1,0.12,1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _Shade, _EmissionColor, _OutlineColor;
            float _Outline, _Cutoff, _Rim, _Gloss;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        // A normal can be zero on paper-thin parts. Dividing by that length would give broken pixels.
        float3 WorldNormal(float3 n) { n = mul(n, (float3x3)GetWorldToObjectMatrix()); return n / max(length(n), 1e-5); }
        struct Attributes { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };

            Varyings vert (Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = WorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(c.a - _Cutoff);
                float3 n = i.normal / max(length(i.normal), 1e-5) * (front ? 1 : -1);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float nl = dot(n, sun.direction);
                // Light, half light, shadow. smoothstep keeps the edges soft.
                half lit = smoothstep(-0.04, 0.06, nl) * 0.7 + smoothstep(0.42, 0.52, nl) * 0.3;
                lit *= lerp(1, sun.shadowAttenuation, 0.85);
                half3 col = c.rgb * lerp(_Shade.rgb, sun.color, lit) * 0.92 + c.rgb * SampleSH(n) * 0.22;
                half rim = smoothstep(0.62, 0.78, 1 - saturate(dot(n, view))) * saturate(n.y + 0.4);
                col += rim * _Rim * lerp(c.rgb, 1, 0.5);
                float3 h = SafeNormalize(sun.direction + view);
                col += smoothstep(0.93, 0.96, dot(n, h)) * _Gloss * 0.6;
                col += _EmissionColor.rgb;
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }

        // The same model again, a little fatter, inside out and dark.
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            struct Varyings { float4 pos : SV_POSITION; float fog : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.pos.xyz);
                float depth = TransformWorldToHClip(w).w;
                w += WorldNormal(v.normal) * _Outline * min(1.3, depth / 20);
                o.pos = TransformWorldToHClip(w);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return half4(MixFog(_OutlineColor.rgb, i.fog), 1); }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.pos = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.pos.xyz), WorldNormal(v.normal), _LightDirection));
                o.pos = ApplyShadowClamping(o.pos);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
}