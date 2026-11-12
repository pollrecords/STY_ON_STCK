// Story in Stock - watercolor lighting for flat 2.5D pictures.
// Light is laid down like glazes of paint: two soft, ragged washes (each with a darker "pooled" line where
// it dries), shadows are a cool pigment (violet by default) instead of black, cast shadows get brushed,
// irregular edges, the colour itself is uneven with drying blooms, every shape has a darker wet edge, and
// pigment settles into the paper grain in the shade. All noise is in world space, so two planes that meet in
// a corner (front wall + side wall) share one continuous wash and grain across the seam.
Shader "Story in Stock/Watercolor"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture", 2D) = "beige" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.35

        [Header(Light and shade)]
        _ShadowTint ("Shadow Pigment", Color) = (0.62, 0.53, 0.58, 1)
        _ShadowStrength ("Shadow Pigment Strength", Range(0,2)) = 1.5
        _LightWarmth ("Light Warmth", Color) = (1, 0.95, 0.86, 1)
        _WashSoftness ("Wash Softness", Range(0.01,1)) = 0.18
        _WashThreshold ("Wash Threshold", Range(0,1)) = 0.5
        _Glazes ("Second Glaze (layered light)", Range(0,1)) = 0.5
        _Bleed ("Edge Bleed (ragged washes)", Range(0,1)) = 0.65
        _BleedScale ("Bleed Size", Float) = 1.4
        _ShadowRag ("Brushed Shadow Edges", Range(0,0.5)) = 0.12
        _LampWash ("Lamps Fill The Shade", Range(0,1)) = 0.35
        _EdgeDarken ("Pooled Paint Line", Range(0,1)) = 0.55

        [Header(Paint)]
        _PigmentVariation ("Uneven Pigment", Range(0,1)) = 0.15
        _Blooms ("Drying Blooms", Range(0,1)) = 0.12
        _WetEdge ("Wet Edge Around Shapes", Range(0,1)) = 0.22
        _PaperShow ("Paper Shows Through Highlights", Range(0,1)) = 0.1

        [Header(Paper)]
        _Granulation ("Granulation In Shade", Range(0,1)) = 0.5
        _PaperGrain ("Paper Grain", Range(0,1)) = 0.2
        _PaperScale ("Paper Grain Size", Float) = 22
        _PaperColor ("Paper Colour", Color) = (0.98, 0.95, 0.89, 1)

        [Toggle] _DebugShadow ("Debug: show sun shadow (white = lit, black = shadow)", Float) = 0
        [HideInInspector] _SrcBlend ("_SrcBlend", Float) = 1
        [HideInInspector] _DstBlend ("_DstBlend", Float) = 0
        [HideInInspector] _ZWrite ("_ZWrite", Float) = 1
        [HideInInspector] _Cull ("_Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half4 _ShadowTint;
            half _ShadowStrength;
            half4 _LightWarmth;
            half _WashSoftness;
            half _WashThreshold;
            half _Glazes;
            half _Bleed;
            float _BleedScale;
            half _ShadowRag;
            half _LampWash;
            half _EdgeDarken;
            half _PigmentVariation;
            half _Blooms;
            half _WetEdge;
            half _PaperShow;
            half _Granulation;
            half _PaperGrain;
            float _PaperScale;
            half4 _PaperColor;
            half _DebugShadow;
        CBUFFER_END

        float Hash3(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float Noise3(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(Hash3(i + float3(0,0,0)), Hash3(i + float3(1,0,0)), f.x),
                             lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x),
                             lerp(Hash3(i + float3(0,1,1)), Hash3(i + float3(1,1,1)), f.x), f.y), f.z);
        }

        float Fbm(float3 p)
        {
            float v = 0.0, a = 0.5;
            for (int o = 0; o < 4; o++) { v += a * Noise3(p); p = p * 2.03 + 11.7; a *= 0.5; }
            return v / 0.9375;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
                float2 rawUV : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.rawUV = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // one wash of light: 0 = bare, 1 = fully covered. "ragged" pushes the edge around like wet paint.
            half Wash(half amount, half threshold, half ragged)
            {
                return smoothstep(threshold - _WashSoftness, threshold + _WashSoftness, amount + ragged);
            }

            // the darker line a wash leaves where it dries
            half PoolLine(half w) { half e = 1.0 - abs(w * 2.0 - 1.0); return e * e * e; }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(albedo.a - _Cutoff);

                float3 n = normalize(i.normalWS) * (IS_FRONT_VFACE(face, 1.0, -1.0));
                float3 pw = i.positionWS;
                float blot = Fbm(pw * _BleedScale);              // mid-size wet blotches
                float big = Fbm(pw * 0.45 + 5.3);                // large uneven pigment
                float grain = Noise3(pw * _PaperScale);          // paper tooth
                float fibre = Noise3(pw * _PaperScale * 3.1 + 2.0);
                half ragged = (blot - 0.5) * _Bleed;

                uint meshLayers = GetMeshRenderingLayer();
                half3 light = 0;
                half3 lamps = 0;
                half amountSum = 0;

                // sun: shadows are looked up at a slightly jittered point, so their edges look brushed, not optical
                float3 jit = (float3(Fbm(pw * 3.1), Fbm(pw * 3.1 + 17.0), Fbm(pw * 3.1 + 31.0)) - 0.5) * _ShadowRag;
                float4 shadowCoord = TransformWorldToShadowCoord(pw + jit);
                Light mainLight = GetMainLight(shadowCoord, pw, half4(1,1,1,1));
                #ifdef _LIGHT_LAYERS
                if (IsMatchingLightLayer(mainLight.layerMask, meshLayers))
                #endif
                {
                    if (_DebugShadow > 0.5) return half4(mainLight.shadowAttenuation.xxx, 1);
                    half ndl = saturate(dot(n, mainLight.direction) * 0.5 + 0.5);
                    half a = ndl * mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                    light += mainLight.color * a;
                    amountSum += a;
                }

                // every other light (lamps, spots, the lightning flash)
                InputData inputData = (InputData)0;
                inputData.positionWS = pw;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint d = 0; d < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); d++)
                {
                    Light l = GetAdditionalLight(d, pw, half4(1,1,1,1));
                    #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(l.layerMask, meshLayers))
                    #endif
                    {
                        // other lights warm and brighten, but the sun decides what is in shade (so its shadows stay visible)
                        half a = saturate(dot(n, l.direction)) * l.shadowAttenuation;
                        light += l.color * a; lamps += l.color * a; amountSum += a * _LampWash;
                    }
                }
                #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, pw, half4(1,1,1,1));
                    #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(l.layerMask, meshLayers))
                    #endif
                    {
                        half a = saturate(dot(n, l.direction)) * l.distanceAttenuation * l.shadowAttenuation;
                        light += l.color * a; lamps += l.color * a; amountSum += a * _LampWash;
                    }
                LIGHT_LOOP_END
                #endif

                // turn the smooth light into layered glazes: a broad first wash and a smaller, brighter second one
                half amount = saturate(amountSum);
                half w1 = Wash(amount, _WashThreshold * 0.6, ragged);
                half w2 = Wash(amount, _WashThreshold * 1.25, ragged * 1.3 + (blot - 0.5) * 0.1);
                half lit = saturate(w1 * (1.0 - _Glazes * 0.5) + w2 * _Glazes * 0.5);
                half3 lightCol = (amountSum > 0.001 ? light / max(amountSum, 0.001) : half3(1,1,1)) * _LightWarmth.rgb;
                half lightPower = saturate(max(max(light.r, light.g), light.b));

                // colour of the pigment: uneven, with blooms (cauliflower rings) where the wash dried
                half3 pigment = albedo.rgb * lerp(1.0, 0.72 + 0.56 * big, _PigmentVariation);
                float ring = abs(Fbm(pw * 1.3 + 3.0) - 0.55);
                pigment *= 1.0 - _Blooms * 0.3 * smoothstep(0.08, 0.0, ring) * (0.4 + 0.6 * big);

                // shade = the same pigment glazed over with a cool colour; light = pigment warmed, thinning toward paper
                half3 ambient = SampleSH(n);
                half3 shade = pigment * ambient * lerp(half3(1,1,1), _ShadowTint.rgb * 1.7, _ShadowStrength);
                shade += pigment * lamps * 0.55; // lamps glow warmly in the shade without washing it away
                // fully lit = the picture as it was painted (warmed a little by the light), so real art keeps its colours
                half3 lit3 = pigment * lerp(half3(1,1,1), lightCol, 0.5) * (0.62 + lightPower * 0.42);
                lit3 = lerp(lit3, _PaperColor.rgb, _PaperShow * w2 * 0.6);
                half3 col = lerp(shade, lit3, lit);

                // dried pool lines at both glaze edges
                col *= 1.0 - (PoolLine(w1) * 0.6 + PoolLine(w2) * 0.4) * _EdgeDarken * 0.45;

                // wet edge around the shape: card borders and the outline of transparent art
                float2 uv = i.rawUV;
                half border = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                half wob = (Noise3(pw * 9.0) - 0.5) * 0.02;
                half edgeUV = 1.0 - smoothstep(0.0, 0.035 + wob, border);
                half edgeA = 1.0 - smoothstep(_Cutoff, saturate(_Cutoff + 0.3), albedo.a);
                col *= 1.0 - max(edgeUV, edgeA) * _WetEdge * 0.45;

                // granulation: pigment settles into the paper's dips, mostly in the shade
                half dips = saturate((1.0 - grain) * 1.4 - 0.2);
                col *= 1.0 - dips * (1.0 - lit * 0.7) * _Granulation * 0.3;
                col *= lerp(1.0, 0.86 + 0.18 * grain + 0.08 * fibre, _PaperGrain);

                col = MixFog(col, i.fog);
                return half4(col, albedo.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                float3 lightDir = _LightDirection;
                #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a;
                clip(a - max(_Cutoff, 0.1));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings DepthVert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half DepthFrag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - max(_Cutoff, 0.1));
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
