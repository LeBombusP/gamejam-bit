Shader "Shatter/Pieces"
{
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" }

        Pass
        {
            Name "Pieces"

            ZWrite On
            ZTest LEqual
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma require geometry
            #pragma only_renderers d3d11 vulkan xboxone xboxseries playstation

            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON

            #pragma vertex PieceVert
            #pragma geometry PieceGeom
            #pragma fragment PieceFrag

            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassCommon.hlsl"

            float  _SH_Amount, _SH_Reverse, _SH_Seed, _SH_Time;
            float4 _SH_Origin;
            static const float WaveRadius = 45.0;
            float  _SH_Stagger;
            float  _SH_ChunkSize, _SH_WholeObject, _SH_WholeRadius;
            float  _SH_ObjectChaos, _SH_ChunkChaos;
            float  _SH_Distance, _SH_Spin, _SH_Swirl, _SH_Shudder;
            float  _SH_Float;
            float4 _SH_GlowColor;
            float4 _SH_BackGlowColor;
            float  _SH_BackGlow, _SH_HeatTint;

            struct PieceAttr
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct PieceV2G
            {
                float3 posRWS    : TEXCOORD0;
                float3 originRWS : TEXCOORD1;
            };
            struct PieceG2F
            {
                float4 positionCS : SV_POSITION;
                float4 origCS     : TEXCOORD0;
                float  heat       : TEXCOORD1;
            };

            float Hash13(float3 p3)
            {
                p3 = frac(p3 * 0.1031);
                p3 += dot(p3, p3.zyx + 31.32);
                return frac((p3.x + p3.y) * p3.z);
            }
            float3 Hash33(float3 p3)
            {
                p3 = frac(p3 * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yxz + 33.33);
                return frac((p3.xxy + p3.yxx) * p3.zyx);
            }

            void Chunk(float3 p, float cell, out float3 site, out float3 id)
            {
                float3 g  = p / cell;
                float3 ip = floor(g);
                float best = 1e9;
                site = p;
                id = ip;

                for (int z = -1; z <= 1; z++)
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float3 c = ip + float3(x, y, z);
                    float3 s = c + Hash33(c + _SH_Seed);
                    float3 d = g - s;
                    float dd = dot(d, d);
                    if (dd < best) { best = dd; site = s * cell; id = c; }
                }
            }

            float3 Rot(float3 v, float3 axis, float ang)
            {
                float s, c;
                sincos(ang, s, c);
                return v * c + cross(axis, v) * s + axis * dot(axis, v) * (1.0 - c);
            }

            PieceV2G PieceVert(PieceAttr v)
            {
                UNITY_SETUP_INSTANCE_ID(v);

                PieceV2G o;
                o.posRWS    = TransformObjectToWorld(v.positionOS);
                o.originRWS = TransformObjectToWorld(float3(0, 0, 0));
                return o;
            }

            [maxvertexcount(3)]
            void PieceGeom(triangle PieceV2G input[3], inout TriangleStream<PieceG2F> stream)
            {
                float3 pA[3];
                pA[0] = GetAbsolutePositionWS(input[0].posRWS);
                pA[1] = GetAbsolutePositionWS(input[1].posRWS);
                pA[2] = GetAbsolutePositionWS(input[2].posRWS);
                float3 triCenter = (pA[0] + pA[1] + pA[2]) / 3.0;

                float3 objOrigin = GetAbsolutePositionWS(input[0].originRWS);
                bool hasPivot = dot(objOrigin, objOrigin) > 1e-4;

                float3 site, cid;
                bool whole = hasPivot
                    && Hash13(objOrigin * 1.13 + 5.1 + _SH_Seed) < _SH_WholeObject
                    && distance(triCenter, objOrigin) < _SH_WholeRadius;

                if (whole)
                {
                    site = objOrigin;
                    cid = objOrigin;
                }
                else
                {
                    float cell = _SH_ChunkSize * (hasPivot ? lerp(0.6, 1.7, Hash13(objOrigin * 1.7 + _SH_Seed)) : 1.0);
                    Chunk(triCenter, cell, site, cid);
                }

                float3 h  = Hash33(cid + _SH_Seed + 3.7);
                float3 h2 = Hash33(cid * 1.91 + 17.0 + _SH_Seed);
                float objHash = hasPivot ? Hash13(objOrigin * 0.37 + _SH_Seed) : h2.z;

                float wave  = saturate(distance(site, _SH_Origin.xyz) / WaveRadius);
                float delay = saturate(wave * (1.0 - _SH_ObjectChaos - _SH_ChunkChaos)
                                       + objHash * _SH_ObjectChaos + h.x * _SH_ChunkChaos);

                float order = lerp(delay, 1.0 - delay, _SH_Reverse);
                float t  = saturate((_SH_Amount - order * _SH_Stagger) / (1.0 - _SH_Stagger));
                float te = 1.0 - (1.0 - t) * (1.0 - t);

                float3 outDir = normalize(site - _SH_Origin.xyz + 1e-3);
                float3 rnd    = normalize(h * 2.0 - 1.0 + 1e-3);
                float3 swirl  = normalize(cross(float3(0, 1, 0), outDir) + 1e-3);
                float3 dir    = normalize(outDir * 0.4 + rnd + swirl * _SH_Swirl);

                float3 offset = dir * (te * _SH_Distance * (0.4 + h2.x));

                float shake = smoothstep(0.0, 0.08, t) * (1.0 - smoothstep(0.08, 0.2, t));
                offset += (h2 - 0.5) * sin(_SH_Time * 90.0 + h.y * 40.0) * shake * _SH_Shudder;

                offset += (h2 - 0.5) * sin(_SH_Time * 2.5 + h.x * 20.0) * _SH_Float * te;

                float3 axis = normalize(h2 * 2.0 - 1.0 + 1e-3);
                float ang = ((h.z * 2.0 - 1.0) * _SH_Spin + sin(_SH_Time * 1.7 + h2.x * 12.0) * 0.25) * te;

                [unroll] for (int i = 0; i < 3; i++)
                {
                    float3 np = site + Rot(pA[i] - site, axis, ang) + offset;

                    PieceG2F o;
                    o.positionCS = TransformWorldToHClip(GetCameraRelativePositionWS(np));
                    o.origCS     = TransformWorldToHClip(input[i].posRWS);
                    o.heat       = te;
                    stream.Append(o);
                }
                stream.RestartStrip();
            }

            float4 PieceFrag(PieceG2F i, bool isFront : SV_IsFrontFace) : SV_Target
            {
                if (i.origCS.w <= 0.0) discard;

                float2 uv = i.origCS.xy / i.origCS.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1.0 - uv.y;
                #endif
                if (any(uv < 0.0) || any(uv > 1.0)) discard;

                uint2 px = min((uint2)(uv * _ScreenSize.xy), (uint2)_ScreenSize.xy - 1);
                float sceneEye = LinearEyeDepth(CustomPassLoadCameraDepth(px), _ZBufferParams);
                float myEye = i.origCS.w;
                if (abs(sceneEye - myEye) > 0.04 * myEye + 0.05) discard;

                float3 col = CustomPassSampleCustomColor(uv).rgb;
                if (!isFront)
                {
                    float3 glow = saturate(_SH_BackGlowColor.rgb) * (0.6 + 0.4 * i.heat);
                    col = lerp(col * 0.7, glow, _SH_BackGlow);
                }
                else
                {
                    col += max(_SH_GlowColor.rgb, 0.0) * saturate(i.heat * _SH_HeatTint);
                }

                return float4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
