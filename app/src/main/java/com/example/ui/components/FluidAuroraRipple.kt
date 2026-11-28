package com.example.ui.components

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInVertically
import androidx.compose.animation.slideOutVertically
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxScope
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBars
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.Nfc
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.composed
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.draw.drawWithCache
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.example.model.AuraPathState
import com.example.ui.theme.ElectricCyan
import com.example.ui.theme.NeonTeal
import com.example.ui.theme.TextPrimary
import com.example.ui.theme.TextSecondary
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin

import com.example.ui.theme.ActiveBeamThemeState

/**
 * Apple iOS 26 Clear Frosted Control Center & Home Screen Glass Card Modifier.
 * Dynamically adapts to `ActiveBeamThemeState.current` so selecting Theme = "iOS 26 Clear"
 * or any Color palette transforms all cards across the app immediately.
 */
fun Modifier.glassLiquidCard(
    cornerRadius: Dp = 24.dp,
    tintColor: Color = ElectricCyan,
    secondaryTint: Color = NeonTeal,
    baseColor: Color = Color(0xFF18222E),
    baseAlpha: Float = 0.42f
): Modifier = composed {
    val activeTheme = ActiveBeamThemeState.current
    val isLight = activeTheme.isLightMode
    val isClear = activeTheme.isIos26ClearMode
    val dynamicPrimary = activeTheme.primaryAccent
    val resolvedBaseColor = activeTheme.cardBaseColor
    val borderColor = activeTheme.cardBorderColor
    val frostAlpha = activeTheme.glassWhiteFrostAlpha
    val rimAlpha = activeTheme.glassRimAlpha

    this
        .clip(RoundedCornerShape(cornerRadius))
        .drawWithCache {
            val radiusPx = cornerRadius.toPx()
            val w = size.width
            val h = size.height
            val effectiveBaseAlpha = when {
                isLight -> 0.88f
                isClear -> 0.54f
                baseAlpha >= 0.90f -> 0.82f
                else -> baseAlpha.coerceIn(0.45f, 0.72f)
            }

            // Neutral Apple iOS 26 Control Center frosted glass fill
            val glassBodyBrush = Brush.linearGradient(
                colors = if (isLight) {
                    listOf(
                        Color.White.copy(alpha = 0.96f),
                        resolvedBaseColor.copy(alpha = effectiveBaseAlpha),
                        activeTheme.pillBaseColor.copy(alpha = 0.68f)
                    )
                } else {
                    listOf(
                        Color.White.copy(alpha = frostAlpha * 0.65f),
                        resolvedBaseColor.copy(alpha = effectiveBaseAlpha),
                        activeTheme.deepNavyColor.copy(alpha = (effectiveBaseAlpha + 0.14f).coerceAtMost(0.92f))
                    )
                },
                start = Offset.Zero,
                end = Offset(w, h)
            )

            // Subtle inner glass refraction cushion along the top-left and bottom-right
            val innerCushionBrush = Brush.linearGradient(
                colors = listOf(
                    Color.White.copy(alpha = if (isLight) 0.75f else 0.24f),
                    Color.Transparent,
                    Color.Transparent,
                    Color.White.copy(alpha = if (isLight) 0.45f else 0.14f)
                ),
                start = Offset.Zero,
                end = Offset(w, h)
            )

            val topLensSheen = Brush.verticalGradient(
                colors = listOf(
                    Color.White.copy(alpha = if (isLight) 0.42f else 0.12f),
                    Color.White.copy(alpha = if (isLight) 0.12f else 0.03f),
                    Color.Transparent
                ),
                startY = 0f,
                endY = (h * 0.45f).coerceAtLeast(1f)
            )

            // Crisp corner-weighted specular border (slate-tinted rim in Light mode so cards stand out cleanly)
            val outerCrystalRim = Brush.linearGradient(
                colors = if (isLight) {
                    listOf(
                        Color.White,
                        borderColor.copy(alpha = 0.92f),
                        dynamicPrimary.copy(alpha = 0.24f),
                        borderColor.copy(alpha = 0.85f)
                    )
                } else {
                    listOf(
                        Color.White.copy(alpha = rimAlpha),
                        Color.White.copy(alpha = 0.22f),
                        dynamicPrimary.copy(alpha = 0.26f),
                        Color.White.copy(alpha = 0.42f)
                    )
                },
                start = Offset.Zero,
                end = Offset(w, h)
            )

            val insetPx = 1.5.dp.toPx()
            val innerCorner = (radiusPx - insetPx).coerceAtLeast(4f)

            onDrawBehind {
                drawRoundRect(
                    brush = glassBodyBrush,
                    cornerRadius = CornerRadius(radiusPx, radiusPx)
                )
                drawRoundRect(
                    brush = topLensSheen,
                    cornerRadius = CornerRadius(radiusPx, radiusPx)
                )
                if (w > insetPx * 4 && h > insetPx * 4) {
                    drawRoundRect(
                        brush = innerCushionBrush,
                        topLeft = Offset(insetPx, insetPx),
                        size = Size(w - insetPx * 2f, h - insetPx * 2f),
                        cornerRadius = CornerRadius(innerCorner, innerCorner),
                        style = Stroke(width = 1.2.dp.toPx())
                    )
                }
                drawRoundRect(
                    brush = outerCrystalRim,
                    cornerRadius = CornerRadius(radiusPx, radiusPx),
                    style = Stroke(width = if (isLight) 1.25.dp.toPx() else 1.15.dp.toPx())
                )
            }
        }
}

/**
 * Apple iOS 26 Control Center & Settings Pill Modifier.
 * Adapts smoothly to Light and Dark Liquid Glass appearance modes.
 */
fun Modifier.glassLiquidPill(
    cornerRadius: Dp = 12.dp,
    tintColor: Color = ElectricCyan,
    baseColor: Color = Color(0xFF28423F)
): Modifier = composed {
    val activeTheme = ActiveBeamThemeState.current
    val isLight = activeTheme.isLightMode
    val dynamicPrimary = activeTheme.primaryAccent
    val resolvedBase = activeTheme.pillBaseColor
    val borderColor = activeTheme.cardBorderColor

    this
        .clip(RoundedCornerShape(cornerRadius))
        .drawWithCache {
            val radiusPx = cornerRadius.toPx()
            val bodyBrush = Brush.linearGradient(
                colors = if (isLight) {
                    listOf(
                        Color.White.copy(alpha = 0.92f),
                        resolvedBase.copy(alpha = 0.95f),
                        dynamicPrimary.copy(alpha = 0.08f)
                    )
                } else {
                    listOf(
                        Color.White.copy(alpha = 0.14f),
                        resolvedBase.copy(alpha = 0.72f),
                        dynamicPrimary.copy(alpha = 0.14f)
                    )
                },
                start = Offset.Zero,
                end = Offset(size.width, size.height)
            )
            val borderBrush = Brush.linearGradient(
                colors = if (isLight) {
                    listOf(
                        Color.White,
                        borderColor.copy(alpha = 0.95f),
                        dynamicPrimary.copy(alpha = 0.25f)
                    )
                } else {
                    listOf(
                        Color.White.copy(alpha = 0.45f),
                        dynamicPrimary.copy(alpha = 0.28f),
                        Color.White.copy(alpha = 0.25f)
                    )
                },
                start = Offset.Zero,
                end = Offset(size.width, size.height)
            )
            onDrawBehind {
                drawRoundRect(
                    brush = bodyBrush,
                    cornerRadius = CornerRadius(radiusPx, radiusPx)
                )
                drawRoundRect(
                    brush = borderBrush,
                    cornerRadius = CornerRadius(radiusPx, radiusPx),
                    style = Stroke(width = 1.1.dp.toPx())
                )
            }
        }
}

/**
 * Apple iOS 26 Clear Glass App Icon Squircle / Control Center Orb.
 * Adapts to Light & Dark modes with crisp contrast.
 */
@Composable
fun GlassLiquidIconOrb(
    modifier: Modifier = Modifier,
    size: Dp = 46.dp,
    cornerRadius: Dp = 14.dp,
    tintColor: Color = ElectricCyan,
    secondaryColor: Color = NeonTeal,
    content: @Composable BoxScope.() -> Unit
) {
    val activeTheme = ActiveBeamThemeState.current
    val isLight = activeTheme.isLightMode
    val dynamicPrimary = activeTheme.primaryAccent
    val dynamicSecondary = activeTheme.secondaryAccent
    val borderColor = activeTheme.cardBorderColor
    val shape = RoundedCornerShape(cornerRadius)
    Box(
        modifier = modifier
            .size(size)
            .clip(shape)
            .drawWithCache {
                val rPx = cornerRadius.toPx()
                val w = this.size.width
                val h = this.size.height

                val squircleBody = Brush.linearGradient(
                    colors = if (isLight) {
                        listOf(
                            Color.White.copy(alpha = 0.96f),
                            dynamicPrimary.copy(alpha = 0.14f),
                            activeTheme.pillBaseColor.copy(alpha = 0.95f)
                        )
                    } else {
                        listOf(
                            Color.White.copy(alpha = 0.24f),
                            dynamicPrimary.copy(alpha = 0.22f),
                            activeTheme.cardBaseColor.copy(alpha = 0.65f),
                            dynamicSecondary.copy(alpha = 0.18f)
                        )
                    },
                    start = Offset(0f, 0f),
                    end = Offset(w, h)
                )

                val topGloss = Brush.radialGradient(
                    colors = listOf(
                        Color.White.copy(alpha = if (isLight) 0.65f else 0.34f),
                        Color.Transparent
                    ),
                    center = Offset(w * 0.22f, h * 0.18f),
                    radius = w * 0.72f
                )

                val innerCushion = Brush.linearGradient(
                    colors = listOf(
                        Color.White.copy(alpha = if (isLight) 0.75f else 0.38f),
                        Color.Transparent,
                        Color.White.copy(alpha = if (isLight) 0.40f else 0.18f)
                    ),
                    start = Offset.Zero,
                    end = Offset(w, h)
                )

                val squircleRim = Brush.linearGradient(
                    colors = if (isLight) {
                        listOf(
                            Color.White,
                            borderColor.copy(alpha = 0.92f),
                            dynamicPrimary.copy(alpha = 0.35f)
                        )
                    } else {
                        listOf(
                            Color.White.copy(alpha = 0.75f),
                            Color.White.copy(alpha = 0.28f),
                            dynamicPrimary.copy(alpha = 0.36f),
                            Color.White.copy(alpha = 0.58f)
                        )
                    },
                    start = Offset.Zero,
                    end = Offset(w, h)
                )

                val inset = 1.6.dp.toPx()
                val innerR = (rPx - inset).coerceAtLeast(2f)

                onDrawBehind {
                    drawRoundRect(
                        brush = squircleBody,
                        cornerRadius = CornerRadius(rPx, rPx)
                    )
                    drawCircle(
                        brush = topGloss,
                        radius = w * 0.72f,
                        center = Offset(w * 0.22f, h * 0.18f)
                    )
                    if (w > inset * 4) {
                        drawRoundRect(
                            brush = innerCushion,
                            topLeft = Offset(inset, inset),
                            size = Size(w - inset * 2f, h - inset * 2f),
                            cornerRadius = CornerRadius(innerR, innerR),
                            style = Stroke(width = 1.2.dp.toPx())
                        )
                    }
                    drawRoundRect(
                        brush = squircleRim,
                        cornerRadius = CornerRadius(rPx, rPx),
                        style = Stroke(width = 1.2.dp.toPx())
                    )
                }
            },
        contentAlignment = Alignment.Center,
        content = content
    )
}

/**
 * Concentric Segmented Ring Emblem from the Settings footer screenshot (`image_2fdad807.png`).
 */
@Composable
fun BeamDropSegmentedEmblem(
    modifier: Modifier = Modifier,
    size: Dp = 54.dp,
    primaryColor: Color = Color(0xFF2DD4BF),
    secondaryColor: Color = Color(0xFF38BDF8)
) {
    Canvas(modifier = modifier.size(size)) {
        val w = this.size.width
        val strokeOuter = w * 0.105f
        val strokeMid = w * 0.095f
        val brush = Brush.linearGradient(
            colors = listOf(primaryColor, secondaryColor),
            start = Offset.Zero,
            end = Offset(w, w)
        )

        // Outer 4 segmented arcs
        val outerInset = strokeOuter / 2f + 2f
        val outerSize = Size(w - outerInset * 2f, w - outerInset * 2f)
        val outerAngles = listOf(-70f to 52f, 20f to 52f, 110f to 52f, 200f to 52f)
        outerAngles.forEach { (startAngle, sweep) ->
            drawArc(
                brush = brush,
                startAngle = startAngle,
                sweepAngle = sweep,
                useCenter = false,
                topLeft = Offset(outerInset, outerInset),
                size = outerSize,
                style = Stroke(width = strokeOuter, cap = StrokeCap.Round)
            )
        }

        // Middle 3 segmented arcs
        val midInset = w * 0.23f
        val midSize = Size(w - midInset * 2f, w - midInset * 2f)
        val midAngles = listOf(-45f to 75f, 75f to 75f, 195f to 75f)
        midAngles.forEach { (startAngle, sweep) ->
            drawArc(
                brush = brush,
                startAngle = startAngle,
                sweepAngle = sweep,
                useCenter = false,
                topLeft = Offset(midInset, midInset),
                size = midSize,
                style = Stroke(width = strokeMid, cap = StrokeCap.Round)
            )
        }

        // Center glowing dot
        drawCircle(
            brush = brush,
            radius = w * 0.12f,
            center = Offset(w * 0.5f, w * 0.5f)
        )
    }
}

/**
 * Apple WWDC25 Liquid Glass Locate Hero Emblem (`podcasts.icon` / AirDrop Locate Squircle from the user's screenshot).
 * Renders the 3D pillowed royal-sapphire squircle with:
 * - `3_circle1`: Outer frosted milky-white translucent glass disc with 34° specular rim
 * - `2_circle2`: Middle frosted white glass C-ring with 34° specular rim
 * - `1_person`: Glowing milky-white 3D glass sphere core + rounded vertical frosted glass stem
 */
@Composable
fun WwdcLiquidGlassLocateEmblem(
    modifier: Modifier = Modifier,
    size: Dp = 116.dp,
    cornerRadius: Dp = 30.dp
) {
    val shape = RoundedCornerShape(cornerRadius)
    Box(
        modifier = modifier
            .size(size)
            .clip(shape)
            .drawWithCache {
                val w = this.size.width
                val h = this.size.height
                val rPx = cornerRadius.toPx()
                val center = Offset(w * 0.5f, h * 0.47f)

                val squircleGradient = Brush.linearGradient(
                    colors = listOf(
                        Color(0xFF60A5FA),
                        Color(0xFF2563EB),
                        Color(0xFF1D4ED8),
                        Color(0xFF172554)
                    ),
                    start = Offset(w * 0.15f, 0f),
                    end = Offset(w * 0.85f, h)
                )

                val topRightPillow = Brush.radialGradient(
                    colors = listOf(
                        Color(0xFFBAE6FD).copy(alpha = 0.65f),
                        Color(0xFF60A5FA).copy(alpha = 0.25f),
                        Color.Transparent
                    ),
                    center = Offset(w * 0.78f, h * 0.22f),
                    radius = w * 0.55f
                )

                val innerCushionStroke = Brush.linearGradient(
                    colors = listOf(
                        Color.White.copy(alpha = 0.75f),
                        Color(0xFFBAE6FD).copy(alpha = 0.52f),
                        Color(0xFF1E40AF).copy(alpha = 0.25f),
                        Color(0xFF93C5FD).copy(alpha = 0.65f)
                    ),
                    start = Offset.Zero,
                    end = Offset(w, h)
                )

                // 3_circle1 (Outer frosted glass disc)
                val rOuter = w * 0.35f
                val outerDiscBrush = Brush.linearGradient(
                    colors = listOf(
                        Color.White.copy(alpha = 0.58f),
                        Color(0xFFE0F2FE).copy(alpha = 0.32f),
                        Color(0xFF93C5FD).copy(alpha = 0.20f)
                    ),
                    start = Offset(center.x - rOuter, center.y - rOuter),
                    end = Offset(center.x + rOuter, center.y + rOuter)
                )

                // 2_circle2 (Middle frosted glass disc)
                val rMid = w * 0.22f
                val midDiscBrush = Brush.linearGradient(
                    colors = listOf(
                        Color.White.copy(alpha = 0.74f),
                        Color(0xFFE0F2FE).copy(alpha = 0.46f),
                        Color(0xFFBAE6FD).copy(alpha = 0.30f)
                    ),
                    start = Offset(center.x - rMid, center.y - rMid),
                    end = Offset(center.x + rMid, center.y + rMid)
                )

                // 1_person (Central glowing white sphere + rounded frosted glass stem)
                val rCore = w * 0.095f
                val coreBrush = Brush.radialGradient(
                    colors = listOf(
                        Color.White,
                        Color(0xFFF0F9FF),
                        Color(0xFFBAE6FD)
                    ),
                    center = Offset(center.x - rCore * 0.2f, center.y - rCore * 0.2f),
                    radius = rCore * 1.3f
                )

                val stemWidth = w * 0.165f
                val stemHeight = h * 0.28f
                val stemTop = center.y + rCore * 1.15f
                val stemLeft = center.x - stemWidth * 0.5f
                val stemBrush = Brush.linearGradient(
                    colors = listOf(
                        Color.White.copy(alpha = 0.92f),
                        Color(0xFFE0F2FE).copy(alpha = 0.72f),
                        Color(0xFF93C5FD).copy(alpha = 0.54f)
                    ),
                    start = Offset(stemLeft, stemTop),
                    end = Offset(stemLeft + stemWidth, stemTop + stemHeight)
                )

                val outerRimBrush = Brush.linearGradient(
                    colors = listOf(
                        Color.White.copy(alpha = 0.95f),
                        Color(0xFFBAE6FD).copy(alpha = 0.75f),
                        Color(0xFF3B82F6).copy(alpha = 0.50f),
                        Color.White.copy(alpha = 0.82f)
                    ),
                    start = Offset.Zero,
                    end = Offset(w, h)
                )

                val cushionInset = 4.dp.toPx()

                onDrawBehind {
                    // 1. Pillowed Sapphire Squircle Fill
                    drawRoundRect(
                        brush = squircleGradient,
                        cornerRadius = CornerRadius(rPx, rPx)
                    )
                    drawCircle(
                        brush = topRightPillow,
                        radius = w * 0.55f,
                        center = Offset(w * 0.78f, h * 0.22f)
                    )
                    // 2. Inner 3D Cushion Bevel
                    drawRoundRect(
                        brush = innerCushionStroke,
                        topLeft = Offset(cushionInset, cushionInset),
                        size = Size(w - cushionInset * 2f, h - cushionInset * 2f),
                        cornerRadius = CornerRadius(rPx - cushionInset, rPx - cushionInset),
                        style = Stroke(width = 5.dp.toPx())
                    )

                    // 3. Group 3_circle1: Outer Frosted Glass Disc + Specular Rim
                    drawCircle(
                        brush = outerDiscBrush,
                        radius = rOuter,
                        center = center
                    )
                    drawCircle(
                        color = Color.White.copy(alpha = 0.78f),
                        radius = rOuter,
                        center = center,
                        style = Stroke(width = 1.6.dp.toPx())
                    )

                    // 4. Group 2_circle2: Middle Frosted Glass Disc + Specular Rim
                    drawCircle(
                        brush = midDiscBrush,
                        radius = rMid,
                        center = center
                    )
                    drawCircle(
                        color = Color.White.copy(alpha = 0.88f),
                        radius = rMid,
                        center = center,
                        style = Stroke(width = 1.8.dp.toPx())
                    )

                    // 5. Group 1_person: Central Glowing Glass Sphere + Frosted Capsule Stem
                    drawCircle(
                        brush = coreBrush,
                        radius = rCore,
                        center = center
                    )
                    drawRoundRect(
                        brush = stemBrush,
                        topLeft = Offset(stemLeft, stemTop),
                        size = Size(stemWidth, stemHeight),
                        cornerRadius = CornerRadius(stemWidth * 0.5f, stemWidth * 0.5f)
                    )
                    drawRoundRect(
                        color = Color.White.copy(alpha = 0.90f),
                        topLeft = Offset(stemLeft, stemTop),
                        size = Size(stemWidth, stemHeight),
                        cornerRadius = CornerRadius(stemWidth * 0.5f, stemWidth * 0.5f),
                        style = Stroke(width = 1.5.dp.toPx())
                    )

                    // 6. Outer Squircle Specular Rim
                    drawRoundRect(
                        brush = outerRimBrush,
                        cornerRadius = CornerRadius(rPx, rPx),
                        style = Stroke(width = 1.8.dp.toPx())
                    )
                }
            }
    )
}

/**
 * Top-Edge WWDC25 Glass Locate & Liquid Wave for Android.
 * Only runs its animation when visible (0% CPU when idle).
 */
@Composable
fun FluidAuroraRipple(
    intensity: Float,
    isContactLocked: Boolean,
    modifier: Modifier = Modifier
) {
    val activeTheme = ActiveBeamThemeState.current
    val targetIntensity = if (isContactLocked) 1f else intensity.coerceIn(0f, 1f)
    val animatedIntensity by animateFloatAsState(
        targetValue = targetIntensity,
        animationSpec = tween(durationMillis = 300, easing = FastOutSlowInEasing),
        label = "glass_liquid_top_intensity"
    )

    if (animatedIntensity <= 0.01f && !isContactLocked) {
        return
    }

    val infiniteTransition = rememberInfiniteTransition(label = "top_liquid_wave_phase")
    val wavePhase by infiniteTransition.animateFloat(
        initialValue = 0f,
        targetValue = (2f * PI).toFloat(),
        animationSpec = infiniteRepeatable(
            animation = tween(durationMillis = 1900, easing = LinearEasing),
            repeatMode = RepeatMode.Restart
        ),
        label = "wave_phase_rad"
    )

    Canvas(modifier = modifier.fillMaxSize()) {
        drawGlassLocateBeaconPulse(
            anchor = Offset(size.width * 0.5f, 0f),
            phase = wavePhase,
            intensity = animatedIntensity,
            maxRadius = size.width * 0.72f,
            isLightMode = activeTheme.isLightMode,
            primaryAccent = activeTheme.primaryAccent,
            secondaryAccent = activeTheme.secondaryAccent
        )
        drawTopGlassLiquidWave(
            phase = wavePhase,
            intensity = animatedIntensity,
            isContactLocked = isContactLocked,
            isLightMode = activeTheme.isLightMode,
            primaryAccent = activeTheme.primaryAccent,
            secondaryAccent = activeTheme.secondaryAccent
        )
    }
}

/**
 * Reusable modifier that renders a clean static WWDC25 Liquid Glass rim around interactive buttons.
 */
fun Modifier.fluidAuraRippleButton(
    enabled: Boolean = true,
    primaryColor: Color = ElectricCyan,
    secondaryColor: Color = NeonTeal,
    cornerRadius: Dp = 18.dp
): Modifier = composed {
    if (!enabled) return@composed this

    this.drawBehind {
        val radiusPx = cornerRadius.toPx()
        val expandPx = 3.dp.toPx()
        drawRoundRect(
            brush = Brush.linearGradient(
                colors = listOf(
                    Color.White.copy(alpha = 0.42f),
                    primaryColor.copy(alpha = 0.30f),
                    secondaryColor.copy(alpha = 0.22f)
                )
            ),
            topLeft = Offset(-expandPx, -expandPx),
            size = Size(size.width + expandPx * 2f, size.height + expandPx * 2f),
            cornerRadius = CornerRadius(radiusPx + expandPx, radiusPx + expandPx),
            style = Stroke(width = 1.3.dp.toPx())
        )
    }
}

/**
 * Apple WWDC25 "Glass Locate" Directional Animation Overlay for Android (synchronized with Windows).
 * Combines:
 * 1. Concentric frosted white/ice-blue 3D Glass Locate lens discs (`3_circle1`, `2_circle2`, `1_core`)
 *    radiating from the target edge (`LEFT`, `RIGHT`, or `TOP`) with 34° specular rims.
 * 2. Smooth translucent Liquid Glass refraction waves along the matching screen edge.
 *
 * Only animates when `auraPathState.isActive` is true (0% idle CPU/battery usage).
 */
@Composable
fun AuraPathCanvasOverlay(
    auraPathState: AuraPathState,
    modifier: Modifier = Modifier
) {
    val activeTheme = ActiveBeamThemeState.current
    val targetAlpha = if (auraPathState.isActive) 1f else 0f
    val overlayAlpha by animateFloatAsState(
        targetValue = targetAlpha,
        animationSpec = tween(
            durationMillis = if (auraPathState.isActive) 240 else 420,
            easing = FastOutSlowInEasing
        ),
        label = "glass_liquid_overlay_alpha"
    )

    if (overlayAlpha <= 0.01f && !auraPathState.isActive) return

    val infiniteTransition = rememberInfiniteTransition(label = "liquid_glass_flow_transition")
    val wavePhase by infiniteTransition.animateFloat(
        initialValue = 0f,
        targetValue = (2f * PI).toFloat(),
        animationSpec = infiniteRepeatable(
            animation = tween(durationMillis = 1650, easing = LinearEasing),
            repeatMode = RepeatMode.Restart
        ),
        label = "liquid_glass_wave_phase"
    )

    val direction = auraPathState.flowDirection.uppercase()
    val progressScale = (0.72f + 0.28f * auraPathState.migrationProgress.coerceIn(0f, 1f)) * overlayAlpha

    Canvas(
        modifier = modifier
            .fillMaxSize()
            .testTag("aura_path_canvas")
    ) {
        when (direction) {
            "LEFT" -> {
                drawGlassLocateBeaconPulse(
                    anchor = Offset(0f, size.height * 0.46f),
                    phase = wavePhase,
                    intensity = progressScale,
                    maxRadius = size.width * 0.78f,
                    isLightMode = activeTheme.isLightMode,
                    primaryAccent = activeTheme.primaryAccent,
                    secondaryAccent = activeTheme.secondaryAccent
                )
                drawSideGlassLiquidWave(
                    isLeftEdge = true,
                    phase = wavePhase,
                    intensity = progressScale,
                    isLightMode = activeTheme.isLightMode,
                    primaryAccent = activeTheme.primaryAccent,
                    secondaryAccent = activeTheme.secondaryAccent
                )
            }
            "RIGHT" -> {
                drawGlassLocateBeaconPulse(
                    anchor = Offset(size.width, size.height * 0.46f),
                    phase = wavePhase,
                    intensity = progressScale,
                    maxRadius = size.width * 0.78f,
                    isLightMode = activeTheme.isLightMode,
                    primaryAccent = activeTheme.primaryAccent,
                    secondaryAccent = activeTheme.secondaryAccent
                )
                drawSideGlassLiquidWave(
                    isLeftEdge = false,
                    phase = wavePhase,
                    intensity = progressScale,
                    isLightMode = activeTheme.isLightMode,
                    primaryAccent = activeTheme.primaryAccent,
                    secondaryAccent = activeTheme.secondaryAccent
                )
            }
            else -> {
                drawGlassLocateBeaconPulse(
                    anchor = Offset(size.width * 0.5f, 0f),
                    phase = wavePhase,
                    intensity = progressScale,
                    maxRadius = size.width * 0.82f,
                    isLightMode = activeTheme.isLightMode,
                    primaryAccent = activeTheme.primaryAccent,
                    secondaryAccent = activeTheme.secondaryAccent
                )
                drawTopGlassLiquidWave(
                    phase = wavePhase,
                    intensity = progressScale,
                    isContactLocked = true,
                    isLightMode = activeTheme.isLightMode,
                    primaryAccent = activeTheme.primaryAccent,
                    secondaryAccent = activeTheme.secondaryAccent
                )
            }
        }
    }
}

/**
 * Apple WWDC25 "Glass Locate" NFC & Proximity Scan Animation Overlay.
 */
@Composable
fun NfcLiquidScanOverlay(
    isScanning: Boolean,
    onDismiss: () -> Unit,
    modifier: Modifier = Modifier
) {
    val activeTheme = ActiveBeamThemeState.current
    val scanAlpha by animateFloatAsState(
        targetValue = if (isScanning) 1f else 0f,
        animationSpec = tween(durationMillis = 280, easing = FastOutSlowInEasing),
        label = "nfc_scan_alpha"
    )

    if (scanAlpha <= 0.01f && !isScanning) return

    val infiniteTransition = rememberInfiniteTransition(label = "nfc_liquid_scan_transition")
    val scanProgress by infiniteTransition.animateFloat(
        initialValue = 0f,
        targetValue = (2f * PI).toFloat(),
        animationSpec = infiniteRepeatable(
            animation = tween(durationMillis = 1900, easing = LinearEasing),
            repeatMode = RepeatMode.Restart
        ),
        label = "nfc_scan_wave_progress"
    )

    Box(
        modifier = modifier
            .fillMaxSize()
            .testTag("nfc_scan_animation_overlay")
    ) {
        Canvas(modifier = Modifier.fillMaxSize()) {
            drawGlassLocateBeaconPulse(
                anchor = Offset(size.width * 0.5f, 0f),
                phase = scanProgress,
                intensity = scanAlpha,
                maxRadius = size.width * 0.82f,
                isLightMode = activeTheme.isLightMode,
                primaryAccent = activeTheme.primaryAccent,
                secondaryAccent = activeTheme.secondaryAccent
            )
            drawTopGlassLiquidWave(
                phase = scanProgress,
                intensity = scanAlpha * 0.9f,
                isContactLocked = true,
                isLightMode = activeTheme.isLightMode,
                primaryAccent = activeTheme.primaryAccent,
                secondaryAccent = activeTheme.secondaryAccent
            )
        }

        AnimatedVisibility(
            visible = isScanning,
            enter = slideInVertically(initialOffsetY = { -it }) + fadeIn(tween(220)),
            exit = slideOutVertically(targetOffsetY = { -it }) + fadeOut(tween(180)),
            modifier = Modifier
                .align(Alignment.TopCenter)
                .windowInsetsPadding(WindowInsets.statusBars)
                .padding(top = 66.dp, start = 20.dp, end = 20.dp)
        ) {
            Row(
                modifier = Modifier
                    .glassLiquidCard(
                        cornerRadius = 22.dp,
                        tintColor = ElectricCyan,
                        secondaryTint = NeonTeal,
                        baseColor = Color(0xFF0F2B70),
                        baseAlpha = 0.88f
                    )
                    .clickable { onDismiss() }
                    .padding(horizontal = 16.dp, vertical = 10.dp)
                    .testTag("nfc_scan_status_pill"),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween
            ) {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    modifier = Modifier.weight(1f, fill = false)
                ) {
                    GlassLiquidIconOrb(
                        size = 36.dp,
                        cornerRadius = 11.dp,
                        tintColor = ElectricCyan,
                        secondaryColor = NeonTeal
                    ) {
                        Icon(
                            imageVector = Icons.Default.Nfc,
                            contentDescription = "NFC Scanning",
                            tint = if (activeTheme.isLightMode) activeTheme.primaryAccent else Color.White,
                            modifier = Modifier.size(18.dp)
                        )
                    }
                    Spacer(modifier = Modifier.width(12.dp))
                    Column {
                        Text(
                            text = "Glass Locate NFC Active",
                            fontSize = 13.sp,
                            fontWeight = FontWeight.Bold,
                            color = TextPrimary
                        )
                        Text(
                            text = "Hold top of phone near another device to locate & beam",
                            fontSize = 11.sp,
                            color = TextSecondary
                        )
                    }
                }
                Spacer(modifier = Modifier.width(8.dp))
                IconButton(
                    onClick = onDismiss,
                    modifier = Modifier
                        .size(28.dp)
                        .testTag("dismiss_nfc_scan_btn")
                ) {
                    Icon(
                        imageVector = Icons.Default.Close,
                        contentDescription = "Close NFC Scan",
                        tint = TextSecondary,
                        modifier = Modifier.size(16.dp)
                    )
                }
            }
        }
    }
}

/**
 * Draws the Apple WWDC25 "Glass Locate" Concentric Frosted Glass Discs (`3_circle1`, `2_circle2`, `1_core`)
 * expanding from the active edge anchor (`TOP`, `LEFT`, or `RIGHT`) with 34° white-ice specular rims.
 */
private fun DrawScope.drawGlassLocateBeaconPulse(
    anchor: Offset,
    phase: Float,
    intensity: Float,
    maxRadius: Float,
    isLightMode: Boolean = false,
    primaryAccent: Color = Color(0xFF0A84FF),
    secondaryAccent: Color = Color(0xFF64D2FF)
) {
    val normProgress = (phase / (2f * PI.toFloat())).coerceIn(0f, 1f)
    val rimColor = if (isLightMode) primaryAccent else Color.White
    val fillTint = if (isLightMode) primaryAccent else secondaryAccent

    // 3 staggered optical Liquid Glass lensing discs (refraction without neon glow)
    for (ringIdx in 0 until 3) {
        val ringProg = (normProgress + ringIdx * 0.333f) % 1f
        val radius = maxRadius * (0.18f + 0.78f * ringProg)
        val fade = (1f - ringProg) * (1f - ringProg * 0.28f) * intensity

        drawCircle(
            brush = Brush.radialGradient(
                colors = listOf(
                    Color.Transparent,
                    fillTint.copy(alpha = (if (isLightMode) 0.05f else 0.06f) * fade),
                    rimColor.copy(alpha = (if (isLightMode) 0.14f else 0.16f) * fade),
                    Color.Transparent
                ),
                center = anchor,
                radius = radius
            ),
            radius = radius,
            center = anchor
        )

        drawCircle(
            brush = Brush.linearGradient(
                colors = listOf(
                    rimColor.copy(alpha = (if (isLightMode) 0.58f else 0.76f) * fade),
                    Color.White.copy(alpha = (if (isLightMode) 0.45f else 0.24f) * fade),
                    fillTint.copy(alpha = 0.22f * fade),
                    rimColor.copy(alpha = (if (isLightMode) 0.44f else 0.56f) * fade)
                ),
                start = Offset(anchor.x - radius, anchor.y - radius),
                end = Offset(anchor.x + radius, anchor.y + radius)
            ),
            radius = radius,
            center = anchor,
            style = Stroke(width = (1.75f - ringIdx * 0.3f).dp.toPx())
        )
    }
}

/**
 * Draws a translucent Apple iOS 26 Liquid Glass refraction wave along the TOP edge of the screen.
 */
private fun DrawScope.drawTopGlassLiquidWave(
    phase: Float,
    intensity: Float,
    isContactLocked: Boolean,
    isLightMode: Boolean = false,
    primaryAccent: Color = Color(0xFF0A84FF),
    secondaryAccent: Color = Color(0xFF64D2FF)
) {
    val w = size.width
    val maxDepth = (if (isContactLocked) 66.dp else 46.dp).toPx() * intensity.coerceIn(0.25f, 1f)
    if (maxDepth <= 1f) return
    val baseTint = if (isLightMode) primaryAccent else Color.White
    val crestTint = if (isLightMode) primaryAccent else secondaryAccent

    for (layer in 0 until 2) {
        val layerPhase = phase + layer * 1.25f
        val baseHeight = maxDepth * (0.86f - layer * 0.24f)
        val amp = maxDepth * (0.22f - layer * 0.05f)
        val steps = 28
        val stepX = w / steps

        val fillPath = Path().apply {
            moveTo(0f, 0f)
            var prevX = 0f
            var prevY = baseHeight + sin(layerPhase) * amp
            lineTo(prevX, prevY)
            for (i in 1..steps) {
                val x = i * stepX
                val angle = (i.toFloat() / steps) * 2f * PI.toFloat() + layerPhase
                val y = baseHeight + sin(angle) * amp + cos(angle * 0.5f - layerPhase) * (amp * 0.40f)
                val midX = (prevX + x) * 0.5f
                val midY = (prevY + y) * 0.5f
                quadraticTo(prevX, prevY, midX, midY)
                prevX = x
                prevY = y
            }
            lineTo(w, prevY)
            lineTo(w, 0f)
            close()
        }

        val alphaScale = (1f - layer * 0.28f) * intensity
        drawPath(
            path = fillPath,
            brush = Brush.verticalGradient(
                colors = listOf(
                    baseTint.copy(alpha = (if (isLightMode) 0.16f else 0.20f) * alphaScale),
                    crestTint.copy(alpha = (if (isLightMode) 0.09f else 0.10f) * alphaScale),
                    Color.Transparent
                ),
                startY = 0f,
                endY = baseHeight + amp * 1.4f
            )
        )

        val rimPath = Path().apply {
            var prevX = 0f
            var prevY = baseHeight + sin(layerPhase) * amp
            moveTo(prevX, prevY)
            for (i in 1..steps) {
                val x = i * stepX
                val angle = (i.toFloat() / steps) * 2f * PI.toFloat() + layerPhase
                val y = baseHeight + sin(angle) * amp + cos(angle * 0.5f - layerPhase) * (amp * 0.40f)
                val midX = (prevX + x) * 0.5f
                val midY = (prevY + y) * 0.5f
                quadraticTo(prevX, prevY, midX, midY)
                prevX = x
                prevY = y
            }
            lineTo(w, prevY)
        }
        drawPath(
            path = rimPath,
            brush = Brush.horizontalGradient(
                colors = listOf(
                    Color.Transparent,
                    crestTint.copy(alpha = (if (isLightMode) 0.42f else 0.36f) * alphaScale),
                    Color.White.copy(alpha = (if (isLightMode) 0.85f else 0.78f) * alphaScale),
                    crestTint.copy(alpha = (if (isLightMode) 0.42f else 0.36f) * alphaScale),
                    Color.Transparent
                )
            ),
            style = Stroke(width = if (layer == 0) 2.0.dp.toPx() else 1.2.dp.toPx(), cap = StrokeCap.Round)
        )
    }
}

/**
 * Draws a translucent Apple iOS 26 Liquid Glass refraction wave along the LEFT or RIGHT vertical screen edge.
 */
private fun DrawScope.drawSideGlassLiquidWave(
    isLeftEdge: Boolean,
    phase: Float,
    intensity: Float,
    isLightMode: Boolean = false,
    primaryAccent: Color = Color(0xFF0A84FF),
    secondaryAccent: Color = Color(0xFF64D2FF)
) {
    val w = size.width
    val h = size.height
    val maxReach = 74.dp.toPx() * intensity.coerceIn(0.28f, 1f)
    if (maxReach <= 1f) return

    val baseTint = if (isLightMode) primaryAccent else Color.White
    val crestTint = if (isLightMode) primaryAccent else secondaryAccent
    val edgeX = if (isLeftEdge) 0f else w
    val dirSign = if (isLeftEdge) 1f else -1f

    for (layer in 0 until 2) {
        val layerPhase = phase + layer * 1.25f
        val baseReach = maxReach * (0.86f - layer * 0.24f)
        val amp = maxReach * (0.22f - layer * 0.05f)
        val steps = 32
        val stepY = h / steps

        val fillPath = Path().apply {
            moveTo(edgeX, 0f)
            var prevY = 0f
            var prevX = edgeX + dirSign * (baseReach * 0.15f)
            lineTo(prevX, prevY)
            for (i in 1..steps) {
                val y = i * stepY
                val yFrac = i.toFloat() / steps
                val envelope = sin(yFrac * PI.toFloat()).coerceIn(0.14f, 1f)
                val angle = yFrac * 3f * PI.toFloat() - layerPhase
                val offset = (baseReach + sin(angle) * amp + cos(angle * 0.6f + layerPhase) * (amp * 0.35f)) * envelope
                val x = edgeX + dirSign * offset
                val midX = (prevX + x) * 0.5f
                val midY = (prevY + y) * 0.5f
                quadraticTo(prevX, prevY, midX, midY)
                prevX = x
                prevY = y
            }
            lineTo(edgeX, h)
            close()
        }

        val alphaScale = (1f - layer * 0.28f) * intensity
        drawPath(
            path = fillPath,
            brush = Brush.horizontalGradient(
                colors = if (isLeftEdge) {
                    listOf(
                        baseTint.copy(alpha = (if (isLightMode) 0.16f else 0.20f) * alphaScale),
                        crestTint.copy(alpha = (if (isLightMode) 0.09f else 0.09f) * alphaScale),
                        Color.Transparent
                    )
                } else {
                    listOf(
                        Color.Transparent,
                        crestTint.copy(alpha = (if (isLightMode) 0.09f else 0.09f) * alphaScale),
                        baseTint.copy(alpha = (if (isLightMode) 0.16f else 0.20f) * alphaScale)
                    )
                },
                startX = if (isLeftEdge) 0f else w - maxReach * 1.3f,
                endX = if (isLeftEdge) maxReach * 1.3f else w
            )
        )

        val rimPath = Path().apply {
            var prevY = 0f
            var prevX = edgeX + dirSign * (baseReach * 0.15f)
            moveTo(prevX, prevY)
            for (i in 1..steps) {
                val y = i * stepY
                val yFrac = i.toFloat() / steps
                val envelope = sin(yFrac * PI.toFloat()).coerceIn(0.14f, 1f)
                val angle = yFrac * 3f * PI.toFloat() - layerPhase
                val offset = (baseReach + sin(angle) * amp + cos(angle * 0.6f + layerPhase) * (amp * 0.35f)) * envelope
                val x = edgeX + dirSign * offset
                val midX = (prevX + x) * 0.5f
                val midY = (prevY + y) * 0.5f
                quadraticTo(prevX, prevY, midX, midY)
                prevX = x
                prevY = y
            }
        }
        drawPath(
            path = rimPath,
            brush = Brush.verticalGradient(
                colors = listOf(
                    Color.Transparent,
                    crestTint.copy(alpha = (if (isLightMode) 0.42f else 0.36f) * alphaScale),
                    Color.White.copy(alpha = (if (isLightMode) 0.85f else 0.78f) * alphaScale),
                    crestTint.copy(alpha = (if (isLightMode) 0.42f else 0.36f) * alphaScale),
                    Color.Transparent
                )
            ),
            style = Stroke(width = if (layer == 0) 2.0.dp.toPx() else 1.2.dp.toPx(), cap = StrokeCap.Round)
        )
    }
}

/**
 * Evaluates a point on a cubic Bezier curve at parameter t in [0, 1].
 */
fun evaluateCubicBezier(
    p0: Offset,
    p1: Offset,
    p2: Offset,
    p3: Offset,
    t: Float
): Offset {
    val u = 1f - t
    val tt = t * t
    val uu = u * u
    val uuu = uu * u
    val ttt = tt * t

    val x = uuu * p0.x + 3f * uu * t * p1.x + 3f * u * tt * p2.x + ttt * p3.x
    val y = uuu * p0.y + 3f * uu * t * p1.y + 3f * u * tt * p2.y + ttt * p3.y
    return Offset(x, y)
}
