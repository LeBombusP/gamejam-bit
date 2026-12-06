Shader "UI/Ember Field"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _EmberColor ("Ember Color", Color) = (1, 0.5, 0.15, 1)
        _Density ("Density", Float) = 9
        _RiseSpeed ("Rise Speed", Float) = 0.06
        _Size ("Size", Range(0.01, 0.25)) = 0.1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;

            v2f vert(appdata input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float hash(float2 position) { return frac(sin(dot(position, float2(127.1, 311.7))) * 43758.5453); }

            fixed4 _EmberColor;
            float _Density;
            float _RiseSpeed;
            float _Size;

            fixed4 frag(v2f input) : SV_Target
            {
                float2 uv = float2(input.uv.x * _ScreenParams.x / _ScreenParams.y, input.uv.y);
                float embers = 0;
                for (int layer = 0; layer < 3; layer++)
                {
                    float depth = 1 + layer * 0.7;
                    float2 position = uv * _Density * depth + layer * float2(0.37, 0.71);
                    position.x += sin(position.y * 0.6 + layer * 2.1 + _Time.y * 0.5) * 0.15;
                    float columnSeed = hash(float2(floor(position.x), layer));
                    position.y += columnSeed * 13 - _Time.y * _RiseSpeed * _Density * (1.6 - layer * 0.3) * (0.7 + 0.6 * columnSeed);
                    float2 cell = floor(position);
                    float2 seed = float2(hash(cell + layer * 19.3), hash(cell.yx + layer * 7.7));
                    float2 local = frac(position) - 0.5 - (seed - 0.5) * 0.5;
                    float flicker = 0.6 + 0.4 * sin(_Time.y * (3 + seed.x * 5) + seed.y * 6.28);
                    embers += smoothstep(_Size, 0, length(local)) * flicker * step(0.55, seed.y) / depth;
                }
                embers = saturate(embers * (1 - input.uv.y * 0.8));
                fixed4 color = input.color;
                color.rgb = lerp(color.rgb, _EmberColor.rgb, embers);
                color.a = max(color.a, embers * _EmberColor.a);
                return color;
            }
            ENDCG
        }
    }
}
