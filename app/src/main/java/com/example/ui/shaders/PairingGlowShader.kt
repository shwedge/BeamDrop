package com.example.ui.shaders

import android.graphics.RuntimeShader
import android.os.Build
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.BlendMode
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ShaderBrush
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.dp

/**
 * Anti-aliased SDF rounded-rectangle perimeter iridescent glow shader in AGSL (API 33+).
 * Renders flowing magenta (#FF2E93) -> warm amber (#FFB84D) -> cyan (#38F3FF) -> violet (#8B5CF6).
 */
const val PAIRING_GLOW_AGSL = """
uniform float2 u_resolution;
uniform float u_phase;
uniform float u_intensity;
uniform float u_cornerRadius;
uniform float u_borderWidth;

float sdRoundedBox(float2 p, float2 b, float r) {
    float2 q = abs(p) - b + r;
    return min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - r;
}

half4 main(float2 fragCoord) {
    float2 halfSize = u_resolution * 0.5;
    float2 centered = fragCoord - halfSize;
    float dist = sdRoundedBox(centered, halfSize - u_borderWidth * 0.5, u_cornerRadius);

    // Anti-aliased inner + outer rim envelope
    float rim = exp(-pow(abs(dist) / max(u_borderWidth * 0.45, 1.0), 2.0));
    float innerWash = exp(-max(-dist, 0.0) / max(u_borderWidth * 3.8, 4.0)) * 0.32;
    float alpha = clamp((rim + innerWash) * u_intensity, 0.0, 1.0);

    float angle = atan(centered.y, centered.x) / 6.2831853 + 0.5;
    float t = fract(angle + u_phase);

    float3 magenta = float3(1.00, 0.18, 0.58); // #FF2E93
    float3 amber   = float3(1.00, 0.72, 0.30); // #FFB84D
    float3 cyan    = float3(0.22, 0.95, 1.00); // #38F3FF
    float3 violet  = float3(0.55, 0.36, 0.96); // #8B5CF6

    float3 col;
    if (t < 0.25) {
        col = mix(magenta, amber, t / 0.25);
    } else if (t < 0.50) {
        col = mix(amber, cyan, (t - 0.25) / 0.25);
    } else if (t < 0.75) {
        col = mix(cyan, violet, (t - 0.50) / 0.25);
    } else {
        col = mix(violet, magenta, (t - 0.75) / 0.25);
    }

    float specularBoost = pow(rim, 2.0) * 0.28;
    float3 finalCol = clamp(col + float3(specularBoost), float3(0.0), float3(1.0));
    return half4(finalCol * alpha, alpha);
}
"""

@Composable
fun IridescentPairingPerimeterBorder(
    intensity: Float,
    modifier: Modifier = Modifier
) {
    if (intensity <= 0.01f) return

    val infiniteTransition = rememberInfiniteTransition(label = "pairing_glow_phase")
    val phase by infiniteTransition.animateFloat(
        initialValue = 0f,
        targetValue = 1f,
        animationSpec = infiniteRepeatable(
            animation = tween(durationMillis = 2800, easing = LinearEasing),
            repeatMode = RepeatMode.Restart
        ),
        label = "pairing_phase"
    )
    val density = LocalDensity.current
    val cornerRadiusPx = with(density) { 28.dp.toPx() }
    val borderWidthPx = with(density) { 10.dp.toPx() }

    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
        val shader = remember { RuntimeShader(PAIRING_GLOW_AGSL) }
        Canvas(modifier = modifier.fillMaxSize()) {
            shader.setFloatUniform("u_resolution", size.width, size.height)
            shader.setFloatUniform("u_phase", phase)
            shader.setFloatUniform("u_intensity", intensity.coerceIn(0f, 1f))
            shader.setFloatUniform("u_cornerRadius", cornerRadiusPx)
            shader.setFloatUniform("u_borderWidth", borderWidthPx)
            drawRect(brush = ShaderBrush(shader), blendMode = BlendMode.Screen)
        }
    } else {
        Canvas(modifier = modifier.fillMaxSize()) {
            val colors = listOf(
                Color(0xFFFF2E93).copy(alpha = intensity * 0.85f),
                Color(0xFFFFB84D).copy(alpha = intensity * 0.85f),
                Color(0xFF38F3FF).copy(alpha = intensity * 0.90f),
                Color(0xFF8B5CF6).copy(alpha = intensity * 0.85f),
                Color(0xFFFF2E93).copy(alpha = intensity * 0.85f)
            )
            val strokePx = borderWidthPx
            drawRoundRect(
                brush = Brush.sweepGradient(colors = colors, center = Offset(size.width * 0.5f, size.height * 0.5f)),
                topLeft = Offset(strokePx * 0.5f, strokePx * 0.5f),
                size = Size(size.width - strokePx, size.height - strokePx),
                cornerRadius = CornerRadius(cornerRadiusPx, cornerRadiusPx),
                style = Stroke(width = strokePx),
                blendMode = BlendMode.Screen
            )
        }
    }
}
