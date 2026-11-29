package com.example.ui.shaders

import android.graphics.RenderEffect
import android.graphics.RuntimeShader
import android.os.Build
import androidx.annotation.RequiresApi
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.composed
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.BlendMode
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asComposeRenderEffect
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.graphicsLayer
import kotlin.math.max
import kotlin.math.pow
import kotlin.math.sqrt

/**
 * 3-Pass Optical Liquid-Glass Prismatic Shockwave Shader in AGSL (Android 13+ / API 33+).
 * Matches Windows PrismaticWave.hlsl math 1:1.
 */
const val PRISMATIC_WAVE_AGSL = """
uniform shader u_backdrop;
uniform float2 u_resolution;
uniform float2 u_origin;
uniform float u_time;
uniform float u_edgeGlow;
uniform float u_refractionStrength;
uniform float u_chromaticSplit;
uniform float u_edgeBloomIntensity;

half4 main(float2 fragCoord) {
    float2 res = max(u_resolution, float2(1.0));
    float2 uv = fragCoord / res;

    float aspect = res.x / res.y;
    float2 delta = (uv - u_origin) * float2(aspect, 1.0);
    float d = length(delta);

    float dxMax = max(u_origin.x, 1.0 - u_origin.x) * aspect;
    float dyMax = max(u_origin.y, 1.0 - u_origin.y);
    float maxCornerDist = sqrt(dxMax * dxMax + dyMax * dyMax);

    float t = clamp(u_time, 0.0, 1.0);
    float hasWave = (t > 0.0005 && t < 0.9995) ? 1.0 : 0.0;

    float R = (1.0 - pow(1.0 - t, 3.2)) * maxCornerDist * 1.15;
    float bandWidth = mix(0.045, 0.140, t);
    float normBand = (d - R) / max(bandWidth, 0.001);
    float band = exp(-(normBand * normBand)) * hasWave;
    float fade = (1.0 - smoothstep(0.65, 1.0, t)) * hasWave;

    float2 dir = delta / max(d, 1e-5);
    float2 dirUv = float2(dir.x / max(aspect, 0.001), dir.y);

    // Pass 1: Liquid-Glass Radial Refraction & 7-Tap Directional Blur
    float waveWeight = band * fade;
    float slope = normBand * waveWeight * u_refractionStrength;
    float2 refractedUv = uv - dirUv * slope;
    float blurRadius = waveWeight * u_refractionStrength * 0.48;

    half4 blurSum = half4(0.0);
    for (int i = -3; i <= 3; i++) {
        float2 sampleUv = clamp(refractedUv + dirUv * (float(i) * blurRadius), float2(0.0), float2(1.0));
        blurSum += u_backdrop.eval(sampleUv * res);
    }
    half4 refractedColor = blurSum / 7.0;

    // Pass 2: Prismatic Chromatic Dispersion Ring
    float chromaOffset = u_chromaticSplit * (0.45 + 0.55 * (1.0 - t));
    float dInner = (d - (R - chromaOffset)) / max(bandWidth * 0.72, 0.001);
    float dCore  = (d - R)                  / max(bandWidth * 0.52, 0.001);
    float dOuter = (d - (R + chromaOffset)) / max(bandWidth * 0.72, 0.001);

    float bandInner = exp(-(dInner * dInner));
    float bandCore  = exp(-(dCore * dCore));
    float bandOuter = exp(-(dOuter * dOuter));

    float distAtten = 1.0 - smoothstep(0.15, maxCornerDist * 1.1, d) * 0.42;
    float prismEnergy = fade * distAtten;

    float3 warmFringe  = float3(1.00, 0.55, 0.25) * bandInner * 0.92;
    float3 coreCrest   = float3(0.92, 0.98, 1.00) * bandCore  * 1.05;
    float3 outerFringe = float3(0.45, 0.35, 1.00) * bandOuter * 0.95;
    float3 prismLight  = (warmFringe + coreCrest + outerFringe) * prismEnergy;

    // Pass 3: Specular Edge Bloom (Continuous drag + Impulse spike peaking at u_time = 0.16)
    float impulseUp   = smoothstep(0.0, 0.16, t);
    float impulseDown = 1.0 - smoothstep(0.16, 0.72, t);
    float impulseSpike = impulseUp * impulseDown * hasWave;

    float bloomDrive = clamp(max(u_edgeGlow, impulseSpike), 0.0, 1.0) * u_edgeBloomIntensity;
    float bloomWidth = mix(0.10, 0.24, bloomDrive);
    float bloomCore = exp(-pow(d / max(bloomWidth * 0.45, 0.001), 2.0));
    float bloomHalo = exp(-pow(d / max(bloomWidth * 1.15, 0.001), 2.0));

    float3 specularBloom = (
        float3(1.00, 0.98, 0.96) * bloomCore * 0.95 +
        float3(0.38, 0.84, 1.00) * bloomHalo * 0.42 +
        float3(0.95, 0.56, 0.85) * bloomHalo * 0.24
    ) * bloomDrive;

    float3 addLight = clamp(prismLight + specularBloom, float3(0.0), float3(1.0));
    float3 outRgb = 1.0 - (1.0 - float3(refractedColor.rgb)) * (1.0 - addLight);

    return half4(clamp(outRgb, float3(0.0), float3(1.0)), refractedColor.a);
}
"""

fun Modifier.prismaticWaveBackdropEffect(
    originNormalized: Offset,
    waveTime: Float,
    edgeGlow: Float,
    refractionStrength: Float,
    chromaticSplit: Float,
    edgeBloomIntensity: Float
): Modifier = composed {
    val active = waveTime > 0.001f || edgeGlow > 0.005f
    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU && active) {
        val shader = remember { RuntimeShader(PRISMATIC_WAVE_AGSL) }
        graphicsLayer {
            val w = size.width.coerceAtLeast(1f)
            val h = size.height.coerceAtLeast(1f)
            shader.setFloatUniform("u_resolution", w, h)
            shader.setFloatUniform("u_origin", originNormalized.x, originNormalized.y)
            shader.setFloatUniform("u_time", waveTime.coerceIn(0f, 1f))
            shader.setFloatUniform("u_edgeGlow", edgeGlow.coerceIn(0f, 1f))
            shader.setFloatUniform("u_refractionStrength", refractionStrength)
            shader.setFloatUniform("u_chromaticSplit", chromaticSplit)
            shader.setFloatUniform("u_edgeBloomIntensity", edgeBloomIntensity)
            renderEffect = RenderEffect.createRuntimeShaderEffect(shader, "u_backdrop").asComposeRenderEffect()
        }
    } else {
        this
    }
}

/**
 * Hardware-accelerated Compose Canvas fallback for API 24-32 devices without RuntimeShader.
 */
@Composable
fun PrismaticWaveFallbackOverlay(
    originNormalized: Offset,
    waveTime: Float,
    edgeGlow: Float,
    chromaticSplit: Float,
    edgeBloomIntensity: Float,
    modifier: Modifier = Modifier
) {
    if (waveTime <= 0.001f && edgeGlow <= 0.005f) return

    Canvas(modifier = modifier.fillMaxSize()) {
        val w = size.width
        val h = size.height
        val ox = originNormalized.x * w
        val oy = originNormalized.y * h
        val center = Offset(ox, oy)

        val dxMax = max(ox, w - ox)
        val dyMax = max(oy, h - oy)
        val maxDist = sqrt(dxMax * dxMax + dyMax * dyMax)

        // Pass 2 equivalent rings on Canvas
        if (waveTime in 0.001f..0.999f) {
            val t = waveTime.coerceIn(0f, 1f)
            val progress = 1f - (1f - t).pow(3.2f)
            val radius = progress * maxDist * 1.15f
            val fade = if (t < 0.65f) 1f else (1f - ((t - 0.65f) / 0.35f)).coerceIn(0f, 1f)
            val splitPx = chromaticSplit * maxDist * (0.45f + 0.55f * (1f - t))

            drawCircle(
                color = Color(0xFFFF8C40).copy(alpha = fade * 0.45f),
                radius = (radius - splitPx).coerceAtLeast(1f),
                center = center,
                style = Stroke(width = 14f + 22f * t),
                blendMode = BlendMode.Screen
            )
            drawCircle(
                color = Color(0xFFEBFAFF).copy(alpha = fade * 0.72f),
                radius = radius.coerceAtLeast(1f),
                center = center,
                style = Stroke(width = 10f + 16f * t),
                blendMode = BlendMode.Screen
            )
            drawCircle(
                color = Color(0xFF7359FF).copy(alpha = fade * 0.45f),
                radius = (radius + splitPx).coerceAtLeast(1f),
                center = center,
                style = Stroke(width = 14f + 22f * t),
                blendMode = BlendMode.Screen
            )
        }

        // Pass 3 specular bloom
        val impulse = if (waveTime <= 0f) 0f else if (waveTime < 0.16f) waveTime / 0.16f else (1f - ((waveTime - 0.16f) / 0.56f)).coerceIn(0f, 1f)
        val drive = max(edgeGlow, impulse) * edgeBloomIntensity
        if (drive > 0.01f) {
            val r = maxDist * (0.14f + 0.22f * drive)
            drawCircle(
                brush = Brush.radialGradient(
                    colors = listOf(
                        Color.White.copy(alpha = (0.85f * drive).coerceIn(0f, 1f)),
                        Color(0xFF38F3FF).copy(alpha = (0.45f * drive).coerceIn(0f, 1f)),
                        Color(0xFFFF2E93).copy(alpha = (0.20f * drive).coerceIn(0f, 1f)),
                        Color.Transparent
                    ),
                    center = center,
                    radius = r
                ),
                radius = r,
                center = center,
                blendMode = BlendMode.Screen
            )
        }
    }
}
