Shader "Sandwright/Sand"
{
    Properties
    {
        _Crest ("Crest", Color) = (0.96, 0.74, 0.42, 1)
        _Pit ("Pit", Color) = (0.42, 0.24, 0.12, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "SandForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Crest;
            float4 _Pit;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float grain = frac(sin(dot(input.positionWS.xz, float2(12.9898, 78.233))) * 43758.5453);
                float3 tint = lerp(_Pit.rgb, _Crest.rgb, saturate(input.color.r));
                tint *= 0.9 + grain * 0.12;
                return half4(tint, 1);
            }
            ENDHLSL
        }
    }
}
