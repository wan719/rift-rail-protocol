Shader "RiftRail/Deck Sides"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _DistrictBlend ("Canyon, Workshop, Snow", Vector) = (1,0,0,0)
        _Shoulder ("Shoulder Band", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _DistrictBlend;
                half _Shoulder;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 faceUV : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 side : TEXCOORD0;
                half front : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionHCS = TransformWorldToHClip(world);
                output.side = float2(world.x, input.faceUV.y);
                output.front = step(input.normalOS.z, -0.8);
                return output;
            }

            half InBand(float value, float lo, float hi, float feather)
            {
                return smoothstep(lo - feather, lo + feather, value)
                    * (1.0 - smoothstep(hi - feather, hi + feather, value));
            }

            half3 Canyon(half3 baseColor, float x, float y, float dx, float dy)
            {
                // The visible ends of the timber sleepers sit below the cap, over the girder edge.
                const float spacing = 0.82;
                float index = floor((x + 0.18) / spacing);
                float tieX = frac((x + 0.18) / spacing) * spacing;
                float shade = frac(index * 0.618034);
                half tie = InBand(tieX, 0.08, 0.34 + shade * 0.052, dx);
                half profile = _Shoulder > 0.5 ? InBand(y, 0.02, 0.80, dy) : InBand(y, 0.63, 1.16, dy);
                half3 timber = lerp(half3(0.078, 0.054, 0.040), half3(0.145, 0.105, 0.067), shade);
                half grain = InBand(y + tieX * 0.45, 0.43, 0.56, dy)
                    + InBand(y - tieX * 0.30, 0.68, 0.75, dy);
                return lerp(baseColor, timber * (1.0 + 0.25 * grain), tie * profile);
            }

            half3 Workshop(half3 baseColor, float x, float y, float dx, float dy)
            {
                if (_Shoulder > 0.5)
                    return lerp(baseColor, half3(0.040, 0.052, 0.055), InBand(y, 0.27, 0.54, dy));

                float plateX = frac((x + 1.73) / 4.8) * 4.8;
                half frame = InBand(plateX, 0.39, 1.69, dx) * InBand(y, 0.13, 0.87, dy);
                half cover = InBand(plateX, 0.47, 1.61, dx) * InBand(y, 0.23, 0.77, dy);
                half ventilation = InBand(plateX, 0.73, 1.35, dx)
                    * (InBand(y, 0.32, 0.42, dy) + InBand(y, 0.57, 0.67, dy));
                float boltX = min(abs(plateX - 0.56), abs(plateX - 1.52));
                half bolts = InBand(boltX, -0.033, 0.033, dx) * InBand(y, 0.38, 0.62, dy);
                half3 color = lerp(baseColor, half3(0.025, 0.032, 0.034), frame);
                color = lerp(color, half3(0.078, 0.094, 0.099), cover);
                color = lerp(color, half3(0.033, 0.041, 0.046), ventilation);
                return lerp(color, half3(0.127, 0.133, 0.126), bolts);
            }

            half3 Snow(half3 baseColor, float x, float y, float dx, float dy)
            {
                if (_Shoulder < 0.5)
                    return lerp(baseColor, half3(0.072, 0.092, 0.105), 0.56);

                float bank = 0.54 + sin(x * 1.57) * 0.16 + sin(x * 4.31 + 1.2) * 0.091;
                half frost = smoothstep(bank - dy, bank + dy, y) * (1.0 - smoothstep(0.95 - dy, 0.95 + dy, y));
                half patch = smoothstep(-0.42 - dx, -0.31 + dx, sin(x * 1.93) + 0.42 * cos(x * 3.31));
                half3 ice = lerp(half3(0.150, 0.202, 0.232), half3(0.302, 0.372, 0.385), y);
                return lerp(baseColor, ice, frost * patch);
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (input.front < 0.5)
                    return _BaseColor;

                float x = input.side.x;
                float y = input.side.y;
                float dx = max(fwidth(x) * 0.65, 0.002);
                float dy = max(fwidth(y) * 0.65, 0.008);
                half3 baseColor = _BaseColor.rgb;
                half3 color = 0;
                if (_DistrictBlend.x > 0)
                    color += Canyon(baseColor, x, y, dx, dy) * _DistrictBlend.x;
                if (_DistrictBlend.y > 0)
                    color += Workshop(baseColor, x, y, dx, dy) * _DistrictBlend.y;
                if (_DistrictBlend.z > 0)
                    color += Snow(baseColor, x, y, dx, dy) * _DistrictBlend.z;
                return half4(color, _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
