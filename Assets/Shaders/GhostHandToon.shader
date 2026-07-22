Shader "Custom/GhostHandToon"
{
    Properties
    {
        [Header(Ghost Base)]
        _BaseColor ("Base Color", Color) = (0.55, 0.85, 1.0, 0.30)
        _ShadeColor ("Shade Color", Color) = (0.25, 0.45, 0.75, 0.30)
        [Header(Toon Shading)]
        _ToonSteps ("Toon Steps", Range(1, 6)) = 3
        _ShadeSoftness ("Band Softness", Range(0.001, 0.3)) = 0.03
        [Header(Rim Line)]
        _RimColor ("Rim Color", Color) = (0.75, 0.95, 1.0, 1.0)
        _RimThreshold ("Rim Threshold", Range(0.05, 1.0)) = 0.55
        _RimSoftness ("Rim Softness", Range(0.001, 0.5)) = 0.06
        _RimIntensity ("Rim Intensity", Range(0, 3)) = 1.6
        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (0.4, 0.9, 1.0, 0.9)
        _OutlineWidth ("Outline Width (mm)", Range(0, 6)) = 1.8
        [Header(Opacity)]
        _Opacity ("Opacity", Range(0, 1)) = 0.6
        [Header(Pulse)]
        _PulseSpeed ("Pulse Speed", Float) = 1.2
        _PulseAmount ("Pulse Amount", Range(0, 0.5)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadeColor;
            half _ToonSteps;
            half _ShadeSoftness;
            half4 _RimColor;
            half _RimThreshold;
            half _RimSoftness;
            half _RimIntensity;
            half4 _OutlineColor;
            half _OutlineWidth;
            half _Opacity;
            half _PulseSpeed;
            half _PulseAmount;
        CBUFFER_END

        half GhostPulse()
        {
            half pulse = sin(_Time.y * _PulseSpeed) * 0.5 + 0.5;
            return lerp(1.0 - _PulseAmount, 1.0, pulse);
        }
        ENDHLSL

        // Depth prepass: keeps the transparent hand from showing its own
        // back faces / finger overlaps through the front surface.
        Pass
        {
            Name "DepthPrepass"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ColorMask 0
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth

            struct AttributesD
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsD
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsD vertDepth(AttributesD input)
            {
                VaryingsD output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetVertexPositionInputs(input.positionOS.xyz).positionCS;
                return output;
            }

            half4 fragDepth(VaryingsD input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return 0;
            }
            ENDHLSL
        }

        // Inverted-hull toon outline. Drawn after the depth prepass so it
        // only survives around the silhouette.
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline

            struct AttributesO
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsO
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsO vertOutline(AttributesO input)
            {
                VaryingsO output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                // _OutlineWidth is in millimeters; world-space extrusion keeps
                // the line width stable at VR scale.
                positionWS += normalize(normalWS) * (_OutlineWidth * 0.001);
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 fragOutline(VaryingsO input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return half4(_OutlineColor.rgb, _OutlineColor.a * _Opacity * GhostPulse());
            }
            ENDHLSL
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.normalWS = normInputs.normalWS;
                output.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);

                Light mainLight = GetMainLight();
                half ndl = saturate(dot(normalWS, mainLight.direction)) ;

                // Quantize diffuse into hard toon bands, with a touch of
                // smoothing per band edge so it doesn't shimmer in VR.
                half steps = max(_ToonSteps, 1.0);
                half banded = floor(ndl * steps) / steps;
                half nextBand = (floor(ndl * steps) + 1.0) / steps;
                half edge = smoothstep(0.0, _ShadeSoftness, frac(ndl * steps) / steps);
                half toon = lerp(banded, nextBand, edge * 0.35);

                half3 lit = lerp(_ShadeColor.rgb, _BaseColor.rgb, toon)
                          * lerp(half3(1, 1, 1), mainLight.color, 0.5);

                // Crisp stepped fresnel rim = toon-style silhouette line.
                half fresnel = 1.0 - saturate(dot(normalWS, viewDirWS));
                half rim = smoothstep(_RimThreshold - _RimSoftness,
                                      _RimThreshold + _RimSoftness, fresnel);

                half pulseMod = GhostPulse();

                half3 color = lit + _RimColor.rgb * rim * _RimIntensity;
                half alpha = saturate((_BaseColor.a + rim * _RimColor.a) * _Opacity * pulseMod);

                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
