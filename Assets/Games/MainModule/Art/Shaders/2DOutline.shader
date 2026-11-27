Shader "Custom/2DOutline"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite Texture", 2D) = "white" {}
        [NoScaleOffset] _OutlineDistanceTex("Outline Distance", 2D) = "white" {}
        _OutlineWidth("Outline Width (Source Pixels)", Range(0, 20)) = 0
        _OutlineColor("Outline Color", Color) = (0, 0, 0, 1)
        _Light("Outline Brightness", Range(1, 5)) = 1
        [HideInInspector] _Color("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        // The distance texture shares the standalone sprite's UVs.
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "CanUseSpriteAtlas" = "False" }
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Cull Off

        Pass
        {
            Name "SpriteOutline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            TEXTURE2D(_OutlineDistanceTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _OutlineColor;
                float _OutlineWidth;
                half _Light;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(UnityFlipSprite(input.positionOS, unity_SpriteProps.xy));
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * unity_SpriteColor * _Color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 sprite = SAMPLE_TEXTURE2D(_MainTex, sampler_LinearClamp, input.uv);

                // Red encodes signed distance in source pixels: -32 inside, +32 outside.
                float distance = (SAMPLE_TEXTURE2D(_OutlineDistanceTex, sampler_LinearClamp, input.uv).r - 0.5) * 64.0;
                float feather = max(0.5 * fwidth(distance), 0.5);
                float inner = smoothstep(-feather, feather, distance);
                float outer = smoothstep(-feather, feather, distance - _OutlineWidth);
                half outlineAlpha = (inner - outer) * _OutlineColor.a * (1.0h - sprite.a);

                // Composite the stroke behind the sprite, then apply the renderer tint and fade to both.
                half3 rgb = sprite.rgb * sprite.a + _OutlineColor.rgb * (_Light * outlineAlpha);
                return half4(rgb * input.color.rgb, sprite.a + outlineAlpha) * input.color.a;
            }
            ENDHLSL
        }
    }
}
