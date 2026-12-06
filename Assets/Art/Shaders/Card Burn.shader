Shader "UI/Card Burn"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Burn ("Burn", Range(0, 1)) = 0
        _EdgeWidth ("Edge Width", Range(0.01, 0.5)) = 0.18
        _EdgeColor ("Edge Color", Color) = (1, 0.6, 0.15, 1)
        _CharColor ("Char Color", Color) = (0.12, 0.03, 0.01, 1)
        _NoiseScale ("Noise Scale", Float) = 7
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

            float _Burn;
            float _EdgeWidth;
            float _NoiseScale;
            fixed4 _EdgeColor;
            fixed4 _CharColor;

            float noise(float2 position)
            {
                float2 cell = floor(position);
                float2 blend = smoothstep(0, 1, frac(position));
                return lerp(lerp(hash(cell), hash(cell + float2(1, 0)), blend.x),
                            lerp(hash(cell + float2(0, 1)), hash(cell + float2(1, 1)), blend.x), blend.y);
            }

            fixed4 frag(v2f input) : SV_Target
            {
                fixed4 texel = tex2D(_MainTex, input.uv);
                fixed4 color = texel * input.color;
                float pattern = 0.5 * noise(input.uv * _NoiseScale) + 0.25 * noise(input.uv * _NoiseScale * 2.3) + 0.25 * input.uv.y;
                float edge = pattern + _EdgeWidth - _Burn * (1 + _EdgeWidth);
                clip(edge);
                float heat = saturate(edge / _EdgeWidth);
                color.rgb = lerp(_EdgeColor.rgb, lerp(_CharColor.rgb, color.rgb, saturate(heat * 2 - 1)), saturate(heat * 2));
                color.a = lerp(texel.a, color.a, saturate(heat * 2 - 1));
                return color;
            }
            ENDCG
        }
    }
}
