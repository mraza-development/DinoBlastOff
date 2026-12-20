// Skybox: two colours from bottom to top, with stars that fade in high above the ground.
Shader "Dino Blast-Off/Gradient Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.2, 0.55, 0.85, 1)
        _Bottom ("Bottom", Color) = (0.75, 0.92, 1, 1)
        _Sun ("Sun (alpha = strength)", Color) = (1, 0.95, 0.7, 1)
        _Stars ("Stars", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Top, _Bottom, _Sun;
            float _Stars;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (float4 v : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v);
                o.dir = v.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                fixed4 c = lerp(_Bottom, _Top, smoothstep(-0.1, 0.45, d.y));
                // Big cartoon sun with two soft rings.
                float sun = dot(d, normalize(float3(0.32, 0.2, 1)));
                c.rgb = lerp(c.rgb, _Sun.rgb, (smoothstep(0.984, 0.985, sun) * 0.16 + smoothstep(0.9915, 0.992, sun) * 0.24 + smoothstep(0.9965, 0.9968, sun) * 0.75) * _Sun.a);
                // One possible star in each small cell of the sky.
                float2 p = d.xy / max(abs(d.z), 0.2) * 45;
                float2 cell = floor(p);
                float r = frac(sin(dot(cell, float2(12.99, 78.23))) * 43758.5);
                float star = step(0.93, r) * smoothstep(0.12, 0.02, length(frac(p) - 0.5));
                return c + star * _Stars;
            }
            ENDHLSL
        }
    }
}
