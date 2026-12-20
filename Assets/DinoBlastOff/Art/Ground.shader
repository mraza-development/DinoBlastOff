// The ground: patchy grass, a dirt road with rough edges and optional sea, all drawn from the world position.
Shader "Dino Blast-Off/Ground"
{
    Properties
    {
        [MainColor] _BaseColor ("Grass", Color) = (0.5,0.7,0.25,1)
        _Road ("Road", Color) = (0.8,0.56,0.34,1)
        _RoadEnd ("Road end (x)", Float) = 31
        _Sea ("Sea", Color) = (0.1,0.65,0.75,1)
        _SeaStart ("Sea starts at (z)", Float) = 1000
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _Road, _Sea;
                float _RoadEnd, _SeaStart;
            CBUFFER_END
            float _DinoScroll;             // moves the ground under the walking dino in the menu

            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings vert (float4 v : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            float hash (float2 p) { p = frac(p * float2(0.1031, 0.1137)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 7.7); }
            float noise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 p = float2(i.world.x + _DinoScroll, i.world.z);
                // Grass in three flat shades.
                float patch1 = noise(p * 0.22 + 100), patch2 = noise(p * 0.75 + 300);
                half3 col = _BaseColor.rgb * (1 + smoothstep(0.52, 0.56, patch1) * 0.13 - smoothstep(0.62, 0.66, patch2) * 0.11);

                // Road with a rough edge, a darker border, wheel ruts and pebbles.
                float edge = abs(p.y) + (noise(p * 1.6 + 500) - 0.5) * 0.7 + smoothstep(_RoadEnd - 1, _RoadEnd + 2, i.world.x) * 5;
                half3 road = _Road.rgb * (1 - smoothstep(0.6, 0.65, noise(p * float2(0.5, 2.4) + 700)) * 0.1);
                road = lerp(road, _Road.rgb * 1.22, smoothstep(0.8, 0.83, noise(p * 3.1 + 900)));
                col = lerp(col, _Road.rgb * 0.68, smoothstep(2.35, 2.28, edge));
                col = lerp(col, road, smoothstep(2.1, 2.03, edge));

                // Sand, foam and sea.
                float shore = p.y - _SeaStart + (noise(p * 0.25 + 40) - 0.5) * 4;
                col = lerp(col, half3(1, 0.88, 0.6), smoothstep(-4, -3.8, shore));
                half3 sea = _Sea.rgb * (1 + smoothstep(0.66, 0.69, noise(p * float2(0.35, 1.3) + float2(_Time.y * 0.5, 0))) * 0.35);
                col = lerp(col, sea, smoothstep(0, 0.1, shore));
                float foam = 0.7 + sin(_Time.y * 1.4) * 0.4;
                col = lerp(col, 1, smoothstep(-0.05, 0.05, shore) * smoothstep(foam + 0.1, foam, shore));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                col *= lerp(half3(0.6, 0.56, 0.82), sun.color, sun.shadowAttenuation) * 0.95 + SampleSH(float3(0, 1, 0)) * 0.15;
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
    }
}