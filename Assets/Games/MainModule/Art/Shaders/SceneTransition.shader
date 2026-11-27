Shader "SnakeUnbound/UI/Scene Transition"
{
    Properties
    {
        [PerRendererData] _MainTex("Desert Artwork", 2D) = "white" {}
        _Opacity("Coverage", Range(0, 1)) = 0
        _Artwork("Artwork", Range(0, 1)) = 0
        _Uncover("Continue Sweep", Float) = 0
        _WindTime("Wind Time", Float) = 0
        _Tracks("Draw Tracks", Float) = 0
        _TrackPhase("Track Phase", Float) = 0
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
            float _Opacity;
            float _Artwork;
            float _Uncover;
            float _WindTime;
            float _Tracks;
            float _TrackPhase;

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

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.11369));
                p += dot(p, p.yx + 19.19);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 blend = frac(p);
                blend = blend * blend * (3.0 - 2.0 * blend);
                float row0 = lerp(Hash(cell), Hash(cell + float2(1.0, 0.0)), blend.x);
                float row1 = lerp(Hash(cell + float2(0.0, 1.0)), Hash(cell + 1.0), blend.x);
                return lerp(row0, row1, blend.y);
            }

            half3 DisplayColor(half3 color)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                return GammaToLinearSpace(color);
                #else
                return color;
                #endif
            }

            half4 TrackMarks(float2 uv)
            {
                float row = step(0.5, uv.y);
                float distanceY = abs(uv.y - lerp(0.30, 0.70, row));
                float x = uv.x * 4.0 + (uv.y - 0.5) * 0.56;
                float tooth = abs(frac(x) - 0.5);
                float bevel = tooth + max(distanceY - 0.08, 0.0) * 1.55;
                float outline = (1.0 - smoothstep(0.27, 0.32, bevel))
                    * (1.0 - smoothstep(0.11, 0.145, distanceY));
                float inset = (1.0 - smoothstep(0.21, 0.26, bevel))
                    * (1.0 - smoothstep(0.064, 0.108, distanceY));
                float phase = floor(x) * 0.25 + row * 0.065 - _TrackPhase;
                float pulse = 0.5 + 0.5 * cos(phase * 6.2831853);
                float alpha = outline * _Opacity * lerp(0.48, 0.94, pulse);
                half3 bronze = lerp(half3(0.51, 0.30, 0.16), half3(0.98, 0.79, 0.47), pulse);
                half3 color = lerp(DisplayColor(half3(0.23, 0.15, 0.09)), DisplayColor(bronze), inset);
                return half4(color * alpha, alpha);
            }

            float2 SandGrains(float2 grid, float density, float2 radii)
            {
                // Measure the pixel footprint before hashing so it stays stable at cell boundaries.
                float feather = clamp(length(fwidth(grid)) * 0.50, 0.014, 0.085);
                float2 cell = floor(grid);
                float variation = Hash(cell + 17.1);
                float2 center = 0.31 + 0.38 * float2(Hash(cell + 4.3), Hash(cell - 7.3));
                float radius = lerp(radii.x, radii.y, variation);
                float distance = length((frac(grid) - center) * float2(0.68, 1.42));
                float shape = 1.0 - smoothstep(max(0.0, radius - feather), radius + feather, distance);
                return float2(shape * step(1.0 - density, Hash(cell + 13.7)), variation);
            }

            half4 Frag(FragmentInput input) : SV_Target
            {
                clip(_Opacity - 0.001);
                float2 uv = input.uv;
                if (_Tracks > 0.5) return TrackMarks(uv);

                // The front enters at the lower left. The trailing edge leaves at the upper right.
                float sweep = lerp(_Opacity, 1.0 - _Opacity, _Uncover);
                float travel = lerp(-0.44, 1.64, sweep);
                float viewportStretch = clamp(_ScreenParams.x * 0.5625 / _ScreenParams.y, 0.58, 2.0);
                float windHeight = uv.y - uv.x * 0.19;
                // The sweep controls coverage. Wind keeps carrying the dust while the scene loads.
                float2 slowWind = float2((uv.x - _WindTime * 0.46) * viewportStretch, windHeight);
                float broad = Noise(slowWind * float2(4.2, 7.6));
                float2 fastWind = float2((uv.x - _WindTime * 1.12) * viewportStretch,
                    windHeight + (broad - 0.5) * 0.16);
                float wisps = Noise(fastWind * float2(8.7, 29.5));
                float grit = Noise(fastWind * float2(48.0, 103.0));
                float front = uv.x + uv.y * 0.19 + (broad - 0.5) * 0.17 + (wisps - 0.5) * 0.074;
                float depth = lerp(travel - front, front - travel, _Uncover);
                float veil = smoothstep(-0.225, 0.10, depth + (wisps - 0.5) * 0.09);
                float core = smoothstep(-0.08, 0.165, depth + (grit - 0.5) * 0.026);
                float alpha = lerp(core, 1.0, veil * lerp(0.19, 0.54, wisps));
                float edge = 1.0 - smoothstep(0.03, 0.25, abs(depth));
                float billow = smoothstep(0.08, 0.93, broad * 0.60 + wisps * 0.34 + grit * 0.06);
                half3 dust = lerp(half3(0.53, 0.34, 0.20), half3(0.88, 0.65, 0.40), billow);
                dust = lerp(dust, half3(0.95, 0.76, 0.52), edge * smoothstep(0.20, 0.77, wisps) * 0.74);
                half3 color = DisplayColor(dust);

                if (_Artwork > 0.001)
                {
                    float screenAspect = _ScreenParams.x / _ScreenParams.y;
                    float artAspect = _MainTex_TexelSize.z / _MainTex_TexelSize.w;
                    float2 crop = min(float2(screenAspect / artAspect, artAspect / screenAspect), 1.0);
                    // Match the authored menu illustration so switching to it has no double edge.
                    half3 desert = tex2D(_MainTex, (uv - 0.5) * (crop / 1.02) + 0.5).rgb;
                    color = lerp(color, desert, _Artwork * (1.0 - edge * 0.70));
                }

                float2 farGrid = float2((uv.x - _WindTime * 1.43) * viewportStretch,
                    windHeight + (wisps - 0.5) * 0.012) * float2(68.0, 86.0);
                float2 nearGrid = float2((uv.x - _WindTime * 2.18) * viewportStretch,
                    windHeight + (broad - 0.5) * 0.026) * float2(39.0, 54.0) + 19.4;
                float2 fineSand = SandGrains(farGrid, 0.21, float2(0.069, 0.142));
                float2 closeSand = SandGrains(nearGrid, 0.15, float2(0.095, 0.167));
                // Keep grains in the body of the cloud as well as in the fringe.
                float particleVisibility = saturate(alpha * 0.72 + edge * 0.63)
                    * smoothstep(0.015, 0.09, _Opacity);
                particleVisibility *= lerp(1.0, 0.24 * (1.0 - smoothstep(0.34, 0.81, uv.y)), _Artwork);
                float lightOnSand = saturate(alpha * 0.76 + (wisps - 0.42) * 0.35);
                half3 fineColor = DisplayColor(lerp(half3(0.63, 0.40, 0.23), half3(0.98, 0.83, 0.57), lightOnSand));
                half3 closeColor = DisplayColor(lerp(half3(0.55, 0.33, 0.17), half3(1.0, 0.86, 0.59),
                    saturate(lightOnSand + (closeSand.y - 0.5) * 0.41)));
                half4 dustLayer = half4(color * alpha, alpha);
                dustLayer = lerp(dustLayer, half4(fineColor, 1.0),
                    fineSand.x * particleVisibility * lerp(0.30, 0.56, fineSand.y));
                return lerp(dustLayer, half4(closeColor, 1.0),
                    closeSand.x * particleVisibility * lerp(0.53, 0.82, closeSand.y));
            }
            ENDHLSL
        }
    }
}
