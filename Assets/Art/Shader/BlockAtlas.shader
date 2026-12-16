Shader "ProcGen/BlockAtlas"
{
    Properties
    {
        _MainTex ("Block Atlas", 2DArray) = "white" {}
        _AtlasSize ("Tiles Per Row", Float) = 4
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "Queue" = "AlphaTest" "IgnoreProjector" = "True" "RenderType" = "TransparentCutout" }
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma require 2darray
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            UNITY_DECLARE_TEX2DARRAY(_MainTex);
            float4 _MainTex_TexelSize;
            float _AtlasSize;
            fixed _Cutoff;

            struct Attributes
            {
                float4 Position : POSITION;
                float2 Uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 Position : SV_POSITION;
                float2 TileUv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.Position = UnityObjectToClipPos(input.Position);
                output.TileUv = input.Uv * _AtlasSize;
                UNITY_TRANSFER_FOG(output, output.Position);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                // Slices run left to right, top to bottom, matching the block texture IDs
                float2 cell = clamp(floor(input.TileUv), 0, _AtlasSize - 1);
                float slice = (_AtlasSize - 1 - cell.y) * _AtlasSize + cell.x;

                // Keeps texels sharp up close while smoothing their edges over one screen pixel
                float2 texel = (input.TileUv - cell) * _MainTex_TexelSize.zw;
                float2 seam = floor(texel + 0.5);
                float2 width = clamp(fwidth(input.TileUv) * _MainTex_TexelSize.zw, 0.0001, 1);
                float2 uv = (seam + clamp((texel - seam) / width, -0.5, 0.5)) * _MainTex_TexelSize.xy;

                fixed4 colour = _MainTex.SampleGrad(sampler_MainTex, float3(uv, slice), ddx(input.TileUv), ddy(input.TileUv));
                clip(colour.a - _Cutoff);
                UNITY_APPLY_FOG(input.fogCoord, colour);

                return fixed4(colour.rgb, 1);
            }
            ENDCG
        }
    }
}
