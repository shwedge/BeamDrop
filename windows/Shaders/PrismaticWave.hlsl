// ============================================================================
// BeamDrop Continuity - 3-Pass Optical Liquid-Glass Prismatic Shockwave (ps_3_0)
// Matches Android PrismaticWaveShader.agsl math 1:1
// ============================================================================

sampler2D u_backdrop : register(s0);

float2 u_resolution         : register(c0);
float2 u_origin             : register(c1);
float  u_time               : register(c2);
float  u_edgeGlow           : register(c3);
float  u_refractionStrength : register(c4);
float  u_chromaticSplit     : register(c5);
float  u_edgeBloomIntensity : register(c6);

float4 main(float2 uv : TEXCOORD0) : COLOR
{
    float aspect = u_resolution.x / max(u_resolution.y, 1.0);
    float2 delta = (uv - u_origin) * float2(aspect, 1.0);
    float d = length(delta);

    // Maximum diagonal distance from origin across viewport
    float dxMax = max(u_origin.x, 1.0 - u_origin.x) * aspect;
    float dyMax = max(u_origin.y, 1.0 - u_origin.y);
    float maxCornerDist = sqrt(dxMax * dxMax + dyMax * dyMax);

    float t = saturate(u_time);
    float hasWave = step(0.0005, t) * step(t, 0.9995);

    // Explosive launch from bezel + exponential deceleration
    float R = (1.0 - pow(1.0 - t, 3.2)) * maxCornerDist * 1.15;
    float bandWidth = lerp(0.045, 0.140, t);
    float normBandDist = (d - R) / max(bandWidth, 0.001);
    float band = exp(-(normBandDist * normBandDist)) * hasWave;
    float fade = (1.0 - smoothstep(0.65, 1.0, t)) * hasWave;

    float2 dir = delta / max(d, 1e-5);
    float2 dirUv = float2(dir.x / max(aspect, 0.001), dir.y);

    // ------------------------------------------------------------------------
    // Pass 1: Liquid-Glass Radial Refraction & 7-Tap Directional Blur
    // ------------------------------------------------------------------------
    float waveWeight = band * fade;
    float slope = ((d - R) / max(bandWidth, 0.001)) * waveWeight * u_refractionStrength;
    float2 refractedUv = uv - dirUv * slope;
    float blurRadius = waveWeight * u_refractionStrength * 0.48;

    float4 blurSum = float4(0.0, 0.0, 0.0, 0.0);
    blurSum += tex2D(u_backdrop, saturate(refractedUv + dirUv * (-3.0 * blurRadius)));
    blurSum += tex2D(u_backdrop, saturate(refractedUv + dirUv * (-2.0 * blurRadius)));
    blurSum += tex2D(u_backdrop, saturate(refractedUv + dirUv * (-1.0 * blurRadius)));
    blurSum += tex2D(u_backdrop, saturate(refractedUv));
    blurSum += tex2D(u_backdrop, saturate(refractedUv + dirUv * ( 1.0 * blurRadius)));
    blurSum += tex2D(u_backdrop, saturate(refractedUv + dirUv * ( 2.0 * blurRadius)));
    blurSum += tex2D(u_backdrop, saturate(refractedUv + dirUv * ( 3.0 * blurRadius)));
    float4 refractedColor = blurSum / 7.0;

    // ------------------------------------------------------------------------
    // Pass 2: Prismatic Chromatic Dispersion Ring (Inner Warm / Core White / Outer Violet)
    // ------------------------------------------------------------------------
    float chromaOffset = u_chromaticSplit * (0.45 + 0.55 * (1.0 - t));
    float dInner = ((d - (R - chromaOffset)) / max(bandWidth * 0.72, 0.001));
    float dCore  = ((d - R)                  / max(bandWidth * 0.52, 0.001));
    float dOuter = ((d - (R + chromaOffset)) / max(bandWidth * 0.72, 0.001));

    float bandInner = exp(-(dInner * dInner));
    float bandCore  = exp(-(dCore * dCore));
    float bandOuter = exp(-(dOuter * dOuter));

    // Peak slightly stronger near bezel and gently attenuate across full desktop
    float distanceAtten = 1.0 - smoothstep(0.15, maxCornerDist * 1.1, d) * 0.42;
    float prismEnergy = fade * distanceAtten;

    float3 warmFringe  = float3(1.00, 0.55, 0.25) * bandInner * 0.92;
    float3 coreCrest   = float3(0.92, 0.98, 1.00) * bandCore  * 1.05;
    float3 outerFringe = float3(0.45, 0.35, 1.00) * bandOuter * 0.95;
    float3 prismLight  = (warmFringe + coreCrest + outerFringe) * prismEnergy;

    // ------------------------------------------------------------------------
    // Pass 3: Specular Edge Bloom (Continuous Drag Glow + Impulse Spike at u_time = 0.16)
    // ------------------------------------------------------------------------
    float impulseUp   = smoothstep(0.0, 0.16, t);
    float impulseDown = 1.0 - smoothstep(0.16, 0.72, t);
    float impulseSpike = impulseUp * impulseDown * hasWave;

    float bloomDrive = saturate(max(u_edgeGlow, impulseSpike)) * u_edgeBloomIntensity;
    float bloomWidth = lerp(0.10, 0.24, bloomDrive);
    float bloomCore  = exp(-pow(d / max(bloomWidth * 0.45, 0.001), 2.0));
    float bloomHalo  = exp(-pow(d / max(bloomWidth * 1.15, 0.001), 2.0));

    float3 specularBloom =
        (float3(1.00, 0.98, 0.96) * bloomCore * 0.95 +
         float3(0.38, 0.84, 1.00) * bloomHalo * 0.42 +
         float3(0.95, 0.56, 0.85) * bloomHalo * 0.24) * bloomDrive;

    // Soft additive / screen composite preserving desktop clarity where idle
    float3 addLight = saturate(prismLight + specularBloom);
    float3 outRgb = 1.0 - (1.0 - refractedColor.rgb) * (1.0 - addLight);

    return float4(saturate(outRgb), 1.0);
}
