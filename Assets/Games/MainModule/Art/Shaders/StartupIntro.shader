Shader "SnakeUnbound/UI/Startup Intro"
{
    Properties
    {
        [PerRendererData] _MainTex("Studio Mark", 2D) = "white" {}
        _Age("Seconds", Float) = 0
        _Visibility("Visibility", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Age;
            float _Visibility;

            struct VertexInput
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct FragmentInput
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            FragmentInput Vert(VertexInput input)
            {
                FragmentInput output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                return output;
            }

            half3 DisplayColor(half3 color)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                return GammaToLinearSpace(color);
                #else
                return color;
                #endif
            }

            half4 Frag(FragmentInput input) : SV_Target
            {
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 offset = (input.uv - 0.5) * float2(aspect, 1.0);
                float width = min(0.86, aspect * 0.82);
                float logoAspect = _MainTex_TexelSize.z / _MainTex_TexelSize.w;
                float2 logoUv = offset * float2(1.0, logoAspect) / width + 0.5;
                float2 clampedUv = saturate(logoUv);
                half4 logo = tex2D(_MainTex, clampedUv);
                float inside = all(logoUv == clampedUv) ? 1.0 : 0.0;

                // A single diagonal pass reveals the emblem. The wordmark follows it into view.
                float front = lerp(-0.62, 0.69, smoothstep(0.04, 0.72, _Age));
                float distanceToFront = front - dot(logoUv - 0.5, float2(0.75, -0.57));
                float reveal = smoothstep(-0.06, 0.13, distanceToFront);
                float emblem = smoothstep(0.02, 0.22, _Age) * lerp(0.035, 1.0, reveal);
                float wordmark = smoothstep(0.35, 0.82, _Age);
                float isEmblem = smoothstep(0.248, 0.269, logoUv.y);
                float flash = smoothstep(0.11, 0.23, _Age) * (1.0 - smoothstep(0.59, 0.81, _Age));
                float sheen = (1.0 - smoothstep(0.008, 0.052, abs(distanceToFront))) * flash;

                float halo = 1.0 - smoothstep(0.04, 0.83, length(offset * float2(0.82, 1.18)));
                float spill = (1.0 - smoothstep(0.015, 0.17, abs(distanceToFront))) * flash * halo;
                half3 stage = lerp(half3(0.019, 0.027, 0.046), half3(0.074, 0.118, 0.177), halo);
                stage += half3(0.016, 0.035, 0.061) * spill;
                half3 metal = saturate(logo.rgb + DisplayColor(half3(0.26, 0.54, 0.78)) * (sheen * isEmblem * 0.35));
                // Fade the mark into the dark field before that field gives way to the menu.
                half markOpacity = logo.a * inside * lerp(wordmark, emblem, isEmblem) * smoothstep(0.63, 0.99, _Visibility);
                half coverage = smoothstep(0.0, 0.76, _Visibility);
                half3 color = lerp(DisplayColor(stage), metal, markOpacity);
                return half4(color * coverage, coverage);
            }
            ENDHLSL
        }
    }
}
