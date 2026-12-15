// Los ajustes activos de PostFX se aplican después de ACES como en la imagen
// original. URP toma la exposición, viñeta y bloom de cada píxel antes de la
// consulta en LogC. Solo se evalúa el operador ACES por entrada de la tabla.
Shader "Hidden/TaxiDriver/StreetGrading"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "StreetGrading"
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Grade
            #pragma multi_compile_local_fragment _ _TONEMAP_ACES _TONEMAP_NEUTRAL
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/PostProcessing/Common.hlsl"

            float4 _Lut_Params, _ColorBalance, _HueSatCon;
            half4 _ColorFilter;

            float3 Contrast(float3 linearRGB)
            {
                float3 pivot = ACEScc_MIDGRAY;
                return max(0.0, LogCToLinear(lerp(pivot, LinearToLogC(linearRGB), _HueSatCon.z)));
            }

            half4 Grade(Varyings input) : SV_Target
            {
                float3 logRGB = GetLutStripValue(input.texcoord, _Lut_Params);
                float3 mapped = ApplyTonemap(max(LogCToLinear(logRGB), 0.0));
                float3 balanced = LMSToLinear(_ColorBalance.rgb * LinearToLMS(mapped));
                // La tabla lineal original tenía 32 nodos. Su primer tramo
                // interpolaba desde negro. Evaluar el contraste directamente
                // en LogC recortaría los tonos más oscuros por debajo de cero.
                const float first = 1.0 / 31.0;
                float3 fraction = saturate(balanced / first);
                float3 filtered = _ColorFilter.rgb * fraction * Contrast(max(first, balanced));
                float luma = Luminance(filtered);
                return half4(saturate(lerp(luma.xxx, filtered, _HueSatCon.y)), 1.0);
            }
            ENDHLSL
        }
    }
}
