Shader "AstroScape/Planet Rim"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, .62, .14, .55)
        _Width ("Halo width", Float) = .22
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Back
            Blend SrcAlpha One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Width;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionOS = positionOS;
                output.positionCS = TransformObjectToHClip(positionOS * (1 + _Width));
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                // Distance from the camera ray to the centre of the unit sphere.
                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                float3 ray = normalize(input.positionOS * (1 + _Width) - eye);
                float radius = length(cross(ray, eye));
                float outer = saturate(1 - (radius - 1) / _Width);
                float glow = smoothstep(.88, .998, radius) * outer * outer;
                return half4(_Tint.rgb, _Tint.a * glow);
            }
            ENDHLSL
        }
    }
}
