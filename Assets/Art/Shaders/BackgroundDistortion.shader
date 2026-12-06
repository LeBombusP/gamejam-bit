Shader "UI/Background Distortion"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _DistortionStrength ("Distortion Strength", Range(0, 0.05)) = 0.012
        _DistortionFrequency ("Distortion Frequency", Float) = 10
        _DistortionSpeed ("Distortion Speed", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _Color;
            float _DistortionStrength;
            float _DistortionFrequency;
            float _DistortionSpeed;

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.color = input.color * _Color;
                output.uv = input.uv;
                return output;
            }

            float4 Fragment(Varyings input) : SV_Target
            {
                float time = _Time.y * _DistortionSpeed;
                float2 offset = float2(
                    sin(input.uv.y * _DistortionFrequency + time),
                    sin(input.uv.x * _DistortionFrequency * 0.7 + time * 1.3) * 0.5);
                return tex2D(_MainTex, input.uv + offset * _DistortionStrength) * input.color;
            }
            ENDHLSL
        }
    }
}
