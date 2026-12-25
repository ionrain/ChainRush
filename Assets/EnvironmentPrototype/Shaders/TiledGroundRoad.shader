Shader "EnvironmentPrototype/Tiled Ground and Road"
{
    Properties
    {
        [NoScaleOffset] _GroundMap ("Ground tile", 2D) = "white" {}
        [NoScaleOffset] _RoadMap ("Road tile", 2D) = "white" {}
        _GroundTint ("Ground tint", Color) = (1,1,1,1)
        _RoadTint ("Road tint", Color) = (1,1,1,1)
        _GroundTileSize ("Ground metres per tile", Float) = 4
        _RoadTileLength ("Road metres per tile along path", Float) = 3
        _RoadTileWidth ("Road metres per tile across path", Float) = 3
        [Toggle(_ROAD_LAYER)] _RoadLayer ("Road surface", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Back
        ZWrite On

        HLSLINCLUDE
        #define _SPECULARHIGHLIGHTS_OFF
        #define _ENVIRONMENTREFLECTIONS_OFF
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_GroundMap); SAMPLER(sampler_GroundMap);
        TEXTURE2D(_RoadMap); SAMPLER(sampler_RoadMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _GroundTint;
            half4 _RoadTint;
            float _GroundTileSize;
            float _RoadTileLength;
            float _RoadTileWidth;
            float _RoadLayer;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 roadMetres : TEXCOORD0;
            float2 groundMetres : TEXCOORD1;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 roadMetres : TEXCOORD2;
            float2 groundMetres : TEXCOORD3;
            half mask : TEXCOORD4;
            half fog : TEXCOORD5;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings Vert(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS = pos.positionCS;
            output.positionWS = pos.positionWS;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.roadMetres = input.roadMetres;
            output.groundMetres = input.groundMetres;
            output.mask = input.color.r;
            output.fog = ComputeFogFactor(pos.positionCS.z);
            return output;
        }
        half3 SurfaceAlbedo(Varyings input)
        {
            half3 albedo = SAMPLE_TEXTURE2D(_GroundMap, sampler_GroundMap,
                input.groundMetres / max(_GroundTileSize, .001)).rgb * _GroundTint.rgb;
            #if defined(_ROAD_LAYER)
                half3 dirt = SAMPLE_TEXTURE2D(_RoadMap, sampler_RoadMap,
                    input.roadMetres / max(float2(_RoadTileLength, _RoadTileWidth), .001)).rgb * _RoadTint.rgb;
                albedo = lerp(albedo, dirt, smoothstep(0, 1, input.mask));
            #endif
            return albedo;
        }
        half4 Frag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            InputData lighting = (InputData)0;
            lighting.positionWS = input.positionWS;
            lighting.positionCS = input.positionCS;
            lighting.normalWS = NormalizeNormalPerPixel(input.normalWS);
            lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            lighting.fogCoord = input.fog;
            lighting.vertexLighting = VertexLighting(input.positionWS, lighting.normalWS);
            lighting.bakedGI = SampleSH(lighting.normalWS);
            lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            lighting.shadowMask = half4(1,1,1,1);

            SurfaceData surface = (SurfaceData)0;
            surface.albedo = SurfaceAlbedo(input);
            surface.normalTS = half3(0,0,1);
            surface.occlusion = 1;
            surface.alpha = 1;
            half4 color = UniversalFragmentPBR(lighting, surface);
            color.rgb = MixFog(color.rgb, input.fog);
            return color;
        }
        half4 Frag2D(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            return half4(SurfaceAlbedo(input), 1);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ROAD_LAYER
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            // The project's Scene View uses Renderer2D; the game camera uses ForwardLit.
            Name "Universal2D"
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag2D
            #pragma shader_feature_local_fragment _ROAD_LAYER
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            half DepthFrag(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }
    }
}
