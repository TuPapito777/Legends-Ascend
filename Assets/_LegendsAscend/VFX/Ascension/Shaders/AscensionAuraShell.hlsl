#ifndef LEGENDS_ASCEND_ASCENSION_AURA_SHELL_INCLUDED
#define LEGENDS_ASCEND_ASCENSION_AURA_SHELL_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_NoiseTex);
SAMPLER(sampler_NoiseTex);

// Shared material layout; textures and engine globals remain outside.
CBUFFER_START(UnityPerMaterial)
    float4 _NoiseScale;
    float4 _Drift;
    float4 _EdgeColor;
    float4 _MidColor;
    float4 _CoreColor;
    float4 _SmokeColor;
    float4 _RimColor;
    float _RiseSpeed;
    float _Inflate;
    float _InflateBottom;
    float _InflateNoise;
    float _DriftAmount;
    float _DriftCurve;
    float _BodyBase;
    float _BodyHeight;
    float _FresnelPower;
    float _FresnelBoost;
    float _NoiseAmp;
    float _HeightFade;
    float _Threshold;
    float _Softness;
    float _Range;
    float _Bands;
    float _Intensity;
    float _RimWidth;
    float _Opacity;
CBUFFER_END

struct ShellAttributes
{
    // Unity supplies the skinned position and normal through standard inputs.
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct ShellVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float height : TEXCOORD2;
    UNITY_VERTEX_OUTPUT_STEREO
};

ShellVaryings ShellVert(ShellAttributes input)
{
    ShellVaryings output = (ShellVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 nWS = TransformObjectToWorldNormal(input.normalOS);
    float h = saturate((posWS.y - _BodyBase) / max(_BodyHeight, 0.01));
    // Low-frequency world noise, identical for both shells, with explicit vertex LOD.
    float2 inflateUV = float2(posWS.x + posWS.z * 0.37, posWS.y - posWS.z * 0.23)
        * 0.65 + float2(0.07, -0.11) * _Time.y;
    float noise = saturate(SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, inflateUV, 0.0).r);
    posWS += nWS * _Inflate * lerp(_InflateBottom, 1.0, h)
        * (1.0 + _InflateNoise * (noise - 0.5));
    posWS += _Drift.xyz * pow(h, max(_DriftCurve, 0.00001)) * _DriftAmount;
    output.positionWS = posWS;
    output.normalWS = nWS;
    output.height = h;
    output.positionCS = TransformWorldToHClip(posWS);
    return output;
}

struct ShellMask
{
    float value;
    float alpha;
    float bandValue;
};

ShellMask EvaluateShellMask(ShellVaryings input, float horizontalOffset)
{
    float3 nWS = SafeNormalize(input.normalWS);
    float3 viewWS = SafeNormalize(GetCameraPositionWS() - input.positionWS);
    float fres = pow(1.0 - saturate(abs(dot(nWS, viewWS))), max(_FresnelPower, 0.00001));
    float u = dot(input.positionWS, UNITY_MATRIX_V[0].xyz) + horizontalOffset;
    float v = input.positionWS.y;
    float2 scaledUV = float2(u * _NoiseScale.x, v * _NoiseScale.y);
    float rise = _Time.y * _RiseSpeed;
    float n0 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, scaledUV - float2(0.0, rise)).r;
    float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, scaledUV * 2.0 - float2(0.0, rise * 1.6)).r;
    float n = saturate((n0 * 2.0 + n1) / 3.0);
    ShellMask mask;
    mask.value = fres * _FresnelBoost + (n - 0.5) * _NoiseAmp
        - (1.0 - input.height) * _HeightFade * (1.0 - fres);
    mask.alpha = smoothstep(_Threshold, _Threshold + max(_Softness, 0.00001), mask.value);
    float bands = max(_Bands, 1.0);
    mask.bandValue = floor(saturate((mask.value - _Threshold) / max(_Range, 0.00001)) * bands) / bands;
    return mask;
}

float3 ShellRamp(float value)
{
    float3 color = lerp(_EdgeColor.rgb, _MidColor.rgb, saturate(value * 2.0));
    return lerp(color, _CoreColor.rgb, saturate(value * 2.0 - 1.0));
}

float4 ShellFrag(ShellVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    ShellMask mask = EvaluateShellMask(input, 0.0);
    return float4(ShellRamp(mask.bandValue) * mask.alpha * _Intensity, mask.alpha);
}

float4 ShellDarkFrag(ShellVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    ShellMask mask = EvaluateShellMask(input, 0.37);
    // Same narrow inner erosion rim as Smoke; width zero disables it.
    float width = max(_RimWidth, 0.0);
    float rimFeather = max(min(max(_Softness, 0.00001), width * 0.5), 0.00001);
    float distanceToEdge = mask.value - _Threshold;
    float rimEnd = max(width, 0.00002);
    float rimMask = step(0.00001, width) * step(0.0, distanceToEdge)
        * (1.0 - smoothstep(max(rimEnd - rimFeather, 0.0), rimEnd, distanceToEdge));
    float3 color = lerp(_SmokeColor.rgb, _RimColor.rgb, rimMask);
    return float4(color, mask.alpha * _Opacity);
}

#endif
