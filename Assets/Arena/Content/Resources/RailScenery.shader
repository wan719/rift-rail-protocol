Shader "RiftRail/Rail Scenery"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _TerrainBlend ("Workshop and Snow Weights", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _TerrainBlend;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 ridgeOffsets : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half4 color : COLOR;
                float2 terrain : TEXCOORD0;
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 position = input.positionOS.xyz;
                position.y += dot(input.ridgeOffsets, _TerrainBlend.xy);
                output.positionHCS = TransformObjectToHClip(position);
                output.color = input.color * _Color;
                output.terrain = position.xy;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                half4 color = input.color;
                float snowline = 2.74 + 0.15 * sin(input.terrain.x * 1.3) + 0.08 * sin(input.terrain.x * 3.8);
                half snow = smoothstep(snowline - 0.18, snowline + 0.32, input.terrain.y) * _TerrainBlend.y;
                color.rgb = lerp(color.rgb, half3(0.73, 0.82, 0.84), snow * 0.74);
                return color;
            }
            ENDHLSL
        }
    }
}
