// See-through bubble that is brightest at its edge. Used for the shield.
Shader "Dino Blast-Off/Bubble"
{
    Properties { [MainColor] _BaseColor ("Colour", Color) = (0.3,0.9,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 world : TEXCOORD1; };
            Varyings vert (float4 p : POSITION, float3 n : NORMAL)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(n);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal), v = GetWorldSpaceNormalizeViewDir(i.world);
                half edge = pow(1 - saturate(dot(n, v)), 2.2);
                half shine = smoothstep(0.93, 0.95, dot(n, normalize(float3(-0.5, 0.7, -0.6))));
                return half4(lerp(_BaseColor.rgb, 1, max(edge * 0.5, shine)), saturate(0.1 + edge * 0.9 + shine * 0.8));
            }
            ENDHLSL
        }
    }
}