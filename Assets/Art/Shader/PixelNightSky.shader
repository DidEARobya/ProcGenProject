Shader "ProcGen/PixelNightSky"
{
    Properties
    {
        [Header(Gradient)]
        _ZenithColour ("Zenith", Color) = (0.035, 0.025, 0.090, 1)
        _MidColour ("Middle", Color) = (0.125, 0.065, 0.240, 1)
        _HorizonColour ("Horizon", Color) = (0.170, 0.330, 0.400, 1)
        _GroundColour ("Below Horizon", Color) = (0.045, 0.040, 0.085, 1)
        _HorizonHeight ("Horizon Glow Height", Range(0.05, 1)) = 0.32

        [Header(Nebula)]
        _NebulaColour ("Nebula", Color) = (0.420, 0.170, 0.700, 1)
        _NebulaAccent ("Nebula Accent", Color) = (0.120, 0.520, 0.560, 1)
        _NebulaStrength ("Nebula Strength", Range(0, 1)) = 0.55
        _NebulaTilt ("Nebula Band Axis", Vector) = (0.55, 0.65, -0.50, 0)

        [Header(Stars)]
        _StarColour ("Stars", Color) = (0.880, 0.900, 1.000, 1)
        _StarDensity ("Star Density", Range(0, 0.02)) = 0.005
        _TwinkleSpeed ("Twinkle Speed", Range(0, 5)) = 1.2

        [Header(Moon)]
        _MoonDirection ("Moon Direction", Vector) = (0.35, 0.50, 1.00, 0)
        _MoonSize ("Moon Size", Range(0.02, 0.4)) = 0.12
        _MoonPhase ("Moon Phase Offset", Range(0, 2)) = 0.60
        _MoonColour ("Moon", Color) = (0.870, 0.840, 1.000, 1)
        _MoonGlow ("Moon Glow", Color) = (0.330, 0.220, 0.620, 1)

        [Header(Pixel Style)]
        _PixelsPerFace ("Pixels Per Cube Face", Range(64, 1024)) = 256
        _ColourSteps ("Colour Steps", Range(4, 64)) = 28
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            half4 _ZenithColour, _MidColour, _HorizonColour, _GroundColour;
            half4 _NebulaColour, _NebulaAccent, _StarColour, _MoonColour, _MoonGlow;
            float4 _NebulaTilt, _MoonDirection;
            float _HorizonHeight, _NebulaStrength, _StarDensity, _TwinkleSpeed;
            float _MoonSize, _MoonPhase, _PixelsPerFace, _ColourSteps;

            struct Attributes
            {
                float4 Position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 Position : SV_POSITION;
                float3 Direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.Position = UnityObjectToClipPos(input.Position);
                output.Direction = input.Position.xyz;
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float3 p)
            {
                float3 cell = floor(p);
                float3 blend = frac(p);
                blend = blend * blend * (3.0 - 2.0 * blend);

                float4 near = float4(Hash(cell), Hash(cell + float3(1, 0, 0)), Hash(cell + float3(0, 1, 0)), Hash(cell + float3(1, 1, 0)));
                float4 far = float4(Hash(cell + float3(0, 0, 1)), Hash(cell + float3(1, 0, 1)), Hash(cell + float3(0, 1, 1)), Hash(cell + float3(1, 1, 1)));
                float4 layer = lerp(near, far, blend.z);
                float2 row = lerp(layer.xz, layer.yw, blend.x);

                return lerp(row.x, row.y, blend.y);
            }

            float Fbm(float3 p)
            {
                return Noise(p) * 0.5 + Noise(p * 2.03 + 17.1) * 0.3 + Noise(p * 4.01 + 41.7) * 0.2;
            }

            // Snaps the view direction to a pixel grid on a cube around the camera
            float3 SnapToPixel(float3 direction, out float3 pixel)
            {
                float3 size = abs(direction);
                float face;
                float2 uv;

                if (size.x >= size.y && size.x >= size.z)
                {
                    face = direction.x > 0 ? 0 : 1;
                    uv = direction.zy / size.x;
                }
                else if (size.y >= size.z)
                {
                    face = direction.y > 0 ? 2 : 3;
                    uv = direction.xz / size.y;
                }
                else
                {
                    face = direction.z > 0 ? 4 : 5;
                    uv = direction.xy / size.z;
                }

                float halfGrid = floor(_PixelsPerFace * 0.5);
                float2 cell = floor(uv * halfGrid);
                uv = (cell + 0.5) / halfGrid;
                pixel = float3(cell + 1024.0, face);

                if (face < 2)
                {
                    return normalize(float3(face < 1 ? 1 : -1, uv.y, uv.x));
                }

                if (face < 4)
                {
                    return normalize(float3(uv.x, face < 3 ? 1 : -1, uv.y));
                }

                return normalize(float3(uv.x, uv.y, face < 5 ? 1 : -1));
            }

            float Bayer(float2 pixel)
            {
                const float4x4 pattern = float4x4(0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5);
                uint2 index = (uint2)fmod(pixel, 4.0);
                return (pattern[index.y][index.x] + 0.5) / 16.0;
            }

            float StarSeed(float3 pixel)
            {
                return Hash(float3(pixel.xy, pixel.z * 57.0 + 11.0));
            }

            float Stars(float3 pixel)
            {
                float limit = 1.0 - _StarDensity;
                float seed = StarSeed(pixel);
                float twinkle = 0.75 + 0.25 * sin(_Time.y * _TwinkleSpeed + seed * 90000.0);
                float star = step(limit, seed) * lerp(0.25, 1.0, Hash(pixel.zyx + 5.0)) * twinkle;

                // The brightest few get a plus shape
                float bigLimit = 1.0 - _StarDensity * 0.06;
                float arms = step(bigLimit, StarSeed(pixel + float3(1, 0, 0))) + step(bigLimit, StarSeed(pixel - float3(1, 0, 0)))
                           + step(bigLimit, StarSeed(pixel + float3(0, 1, 0))) + step(bigLimit, StarSeed(pixel - float3(0, 1, 0)));
                star = max(star, step(bigLimit, seed));

                return max(star, saturate(arms) * 0.45);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 pixel;
                float3 direction = SnapToPixel(normalize(input.Direction), pixel);
                float height = direction.y;

                float3 colour = lerp(_MidColour.rgb, _ZenithColour.rgb, smoothstep(0.1, 0.85, height));
                colour = lerp(_HorizonColour.rgb, colour, smoothstep(0.0, _HorizonHeight, height));

                float skyMask = smoothstep(0.02, 0.35, height);
                float band = saturate(1.0 - abs(dot(direction, normalize(_NebulaTilt.xyz))) * 1.9);
                float cloud = smoothstep(0.38, 0.78, Fbm(direction * 3.2 + 7.0));
                float accent = smoothstep(0.45, 0.75, Fbm(direction * 4.5 + 31.0));
                float3 nebula = lerp(_NebulaColour.rgb, _NebulaAccent.rgb, accent);
                colour += nebula * cloud * band * _NebulaStrength * skyMask;

                float3 moonForward = normalize(_MoonDirection.xyz);
                float3 moonRight = normalize(cross(float3(0, 1, 0), moonForward));
                float3 moonUp = cross(moonForward, moonRight);
                float2 moonUv = float2(dot(direction, moonRight), dot(direction, moonUp)) / _MoonSize;
                float facing = step(0.0, dot(direction, moonForward));
                float moonDistance = length(moonUv);
                float disc = step(moonDistance, 1.0) * facing;
                float lit = disc * step(1.0, length(moonUv - float2(0.75, 0.35) * _MoonPhase));

                colour += Stars(pixel) * _StarColour.rgb * skyMask * (1.0 - disc);
                colour += _MoonGlow.rgb * facing * exp(-max(moonDistance - 0.6, 0.0) * 0.9) * (1.0 - disc) * 0.8;

                float crater = smoothstep(0.50, 0.62, Noise(float3(moonUv * 2.6 + 9.0, 3.0)));
                float3 moonLit = _MoonColour.rgb * (1.0 - crater * 0.22) * (1.0 - saturate(dot(moonUv, float2(0.5, 0.3))) * 0.25);
                float3 moonDark = colour * 0.55 + _MoonGlow.rgb * 0.22;
                colour = lerp(colour, lerp(moonDark, moonLit, lit), disc);

                colour = lerp(colour, _GroundColour.rgb, smoothstep(0.0, -0.22, height));
                colour = floor(saturate(colour) * _ColourSteps + Bayer(pixel.xy)) / _ColourSteps;

                return half4(colour, 1);
            }
            ENDCG
        }
    }

    Fallback Off
}
