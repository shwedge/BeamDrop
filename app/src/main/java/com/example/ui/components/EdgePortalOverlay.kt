package com.example.ui.components

import android.graphics.BitmapFactory
import android.os.Build
import android.util.Base64
import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Description
import androidx.compose.material.icons.filled.Folder
import androidx.compose.material.icons.filled.Image
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.runtime.withFrameNanos
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.shadow
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import coil.compose.AsyncImage
import com.example.model.EdgePortalState
import com.example.model.PortalEdge
import com.example.model.PortalPhase
import com.example.portal.AnimationLabConfig
import com.example.ui.shaders.IridescentPairingPerimeterBorder
import com.example.ui.shaders.PrismaticWaveFallbackOverlay
import com.example.ui.theme.ActiveBeamThemeState
import kotlinx.coroutines.delay
import kotlin.math.abs
import kotlin.math.max
import kotlin.math.pow
import kotlin.math.roundToInt

/**
 * Full-screen synchronized Edge-Portal & Prismatic Refraction overlay for Android:
 * - PAIR_IGNITE: AGSL SDF iridescent perimeter glow + warm-white edge bloom (peak 120ms, alpha 0.95)
 * - DRAG_EDGE: Real-time finger-Y optical edge bloom (on API < 33 fallback Canvas; API 33+ runs AGSL RenderEffect on root)
 * - BEZEL_CROSS: Scheduled shockwave + incoming 3D rotateY (+/-22deg -> 0deg, 1.0x -> 1.18x) & Semi-Implicit Euler spring landing card
 * - Debug Mode HUD: Live FPS + frame-time readout when AnimationLabConfig.debugHudEnabled is active
 */
@Composable
fun EdgePortalOverlay(
    portalState: EdgePortalState,
    labConfig: AnimationLabConfig = AnimationLabConfig(),
    waveTime: Float = 0f,
    originNormalized: Offset = Offset(1f, 0.5f),
    modifier: Modifier = Modifier
) {
    val activeTheme = ActiveBeamThemeState.current
    val isLight = activeTheme.isLightMode
    val density = LocalDensity.current

    val isVisiblePhase = portalState.isActive &&
        portalState.phase != PortalPhase.IDLE &&
        portalState.phase != PortalPhase.DRAG_CANCEL

    val visibilityAlpha by animateFloatAsState(
        targetValue = if (isVisiblePhase) 1f else 0f,
        animationSpec = tween(durationMillis = if (isVisiblePhase) 160 else 300, easing = FastOutSlowInEasing),
        label = "portal_visibility"
    )

    // Pair warm-white bloom peaking at 120ms (alpha 0.95) during handshake commit
    val pairBloomAnim = remember { Animatable(0f) }
    LaunchedEffect(portalState.sessionId, portalState.phase) {
        if (portalState.phase == PortalPhase.PAIR_IGNITE && portalState.isActive) {
            pairBloomAnim.snapTo(0f)
            pairBloomAnim.animateTo(0.95f, tween(durationMillis = 120, easing = FastOutSlowInEasing))
            pairBloomAnim.animateTo(0f, tween(durationMillis = 480, easing = FastOutSlowInEasing))
        } else {
            pairBloomAnim.snapTo(0f)
        }
    }

    // Semi-Implicit Euler incoming 3D perspective card trajectory (22deg -> 0deg over 220ms, 1.0x -> 1.18x -> 0.42x)
    var cardProgress by remember { mutableFloatStateOf(0f) }
    var cardRotateY by remember { mutableFloatStateOf(0f) }
    var cardScale by remember { mutableFloatStateOf(1f) }
    var cardOpacity by remember { mutableFloatStateOf(0f) }
    var cardPosXNorm by remember { mutableFloatStateOf(0.5f) }
    var cardPosYNorm by remember { mutableFloatStateOf(0.5f) }

    LaunchedEffect(portalState.sessionId, portalState.phase, portalState.isOutgoing) {
        if (portalState.phase == PortalPhase.BEZEL_CROSS && portalState.isActive && !portalState.isOutgoing) {
            if (portalState.scheduledDelayMs in 1L..250L) {
                delay(portalState.scheduledDelayMs)
            }
            val startSign = if (portalState.edge == PortalEdge.RIGHT) 1f else -1f
            var x = if (portalState.edge == PortalEdge.RIGHT) 1.12f else -0.12f
            var y = portalState.normalizedY.coerceIn(0.18f, 0.82f)
            var vx = if (portalState.edge == PortalEdge.RIGHT) -2.2f else 2.2f
            var vy = portalState.velocity.coerceIn(-1.5f, 1.5f) * 0.25f
            val glideTargetX = 0.5f
            val glideTargetY = portalState.normalizedY.coerceIn(0.24f, 0.68f)

            var elapsed = 0f
            var lastNs = 0L
            cardOpacity = 1f
            while (elapsed < 1.05f) {
                withFrameNanos { frameNs ->
                    val dt = if (lastNs == 0L) 0.016f else ((frameNs - lastNs) / 1_000_000_000f).coerceIn(0.001f, 0.033f)
                    lastNs = frameNs
                    elapsed += dt

                    // Phase 3: 0 -> 220ms RotateY 22deg -> 0deg & scale 1.0x -> 1.18x
                    if (elapsed <= 0.22f) {
                        val u = (elapsed / 0.22f).coerceIn(0f, 1f)
                        val ease = 1f - (1f - u).pow(3f)
                        cardRotateY = startSign * 22f * (1f - ease)
                        cardScale = 1f + 0.18f * ease
                    } else {
                        cardRotateY = 0f
                    }

                    // Semi-implicit Euler spring integration
                    val fx = (labConfig.springStiffness * (glideTargetX - x) - labConfig.springDamping * vx) / 60f
                    val fy = (labConfig.springStiffness * (glideTargetY - y) - labConfig.springDamping * vy) / 60f
                    vx += fx * dt
                    vy += fy * dt
                    x += vx * dt
                    y += vy * dt

                    if (elapsed > 0.30f) {
                        val arcT = ((elapsed - 0.30f) / 0.32f).coerceIn(0f, 1f)
                        val arcEase = 1f - (1f - arcT).pow(3f)
                        cardScale = 1.18f + (0.42f - 1.18f) * arcEase
                    }
                    cardOpacity = if (elapsed > 0.72f) (1f - ((elapsed - 0.72f) / 0.33f)).coerceIn(0f, 1f) else 1f
                    cardPosXNorm = x
                    cardPosYNorm = y
                    cardProgress = elapsed
                }
            }
            cardOpacity = 0f
        } else {
            cardOpacity = 0f
        }
    }

    // Real-Time FPS & Frame-Time tracker when Debug HUD is active
    var fpsText by remember { mutableStateOf("") }
    LaunchedEffect(labConfig.debugHudEnabled) {
        if (labConfig.debugHudEnabled) {
            var smoothedMs = 16.6f
            var lastNs = 0L
            while (true) {
                withFrameNanos { ns ->
                    if (lastNs != 0L) {
                        val ms = ((ns - lastNs) / 1_000_000f).coerceIn(0.5f, 100f)
                        smoothedMs = smoothedMs * 0.88f + ms * 0.12f
                        val fps = 1000f / max(0.1f, smoothedMs)
                        fpsText = String.format("PORTAL %.1f FPS | %.2f ms", fps, smoothedMs)
                    }
                    lastNs = ns
                }
            }
        } else {
            fpsText = ""
        }
    }

    if (visibilityAlpha <= 0.005f && cardOpacity <= 0.005f && !labConfig.debugHudEnabled && waveTime <= 0.001f) {
        return
    }

    Box(modifier = modifier.fillMaxSize()) {
        // Phase 1: Iridescent perimeter shader border during PAIR_IGNITE
        val pairIntensity = if (portalState.phase == PortalPhase.PAIR_IGNITE && portalState.isActive) {
            visibilityAlpha * 0.92f
        } else {
            0f
        }
        IridescentPairingPerimeterBorder(intensity = pairIntensity)

        // Warm-white bloom peak at 120ms during handshake commit
        if (pairBloomAnim.value > 0.01f) {
            Canvas(modifier = Modifier.fillMaxSize()) {
                val r = size.minDimension * 0.42f
                val cx = originNormalized.x * size.width
                val cy = originNormalized.y * size.height
                drawCircle(
                    brush = Brush.radialGradient(
                        colors = listOf(
                            Color(0xFFFFFCF5).copy(alpha = pairBloomAnim.value),
                            Color(0xFF38F3FF).copy(alpha = pairBloomAnim.value * 0.45f),
                            Color.Transparent
                        ),
                        center = Offset(cx, cy),
                        radius = r
                    ),
                    radius = r,
                    center = Offset(cx, cy)
                )
            }
        }

        // API < 33 Canvas Fallback Shockwave + Edge Bloom (API 33+ runs real AGSL RenderEffect on root UI)
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU) {
            val dragGlow = if (portalState.phase == PortalPhase.DRAG_EDGE) portalState.dragProgress else 0f
            PrismaticWaveFallbackOverlay(
                originNormalized = originNormalized,
                waveTime = waveTime,
                edgeGlow = dragGlow,
                chromaticSplit = labConfig.chromaticSplit,
                edgeBloomIntensity = labConfig.edgeBloomIntensity
            )
        }

        // Phase 2: Razor-Sharp Floating Outgoing Thumbnail Stack above the 24dp blur + 24% dark scrim
        if (portalState.isActive && portalState.isOutgoing && portalState.phase == PortalPhase.DRAG_EDGE && portalState.dragProgress > 0.03f) {
            val dirSign = if (portalState.edge == PortalEdge.LEFT) -1f else 1f
            val travelDp = dirSign * (portalState.dragProgress * 125f)
            val liftScale = 1.06f
            Box(
                modifier = Modifier
                    .fillMaxSize()
                    .padding(horizontal = 24.dp),
                contentAlignment = Alignment.Center
            ) {
                Box(
                    modifier = Modifier
                        .graphicsLayer {
                            translationX = with(density) { travelDp.dp.toPx() }
                            translationY = with(density) { ((portalState.normalizedY - 0.5f) * 260f).dp.toPx() }
                            rotationZ = dirSign * portalState.dragProgress * 3.5f
                            rotationY = dirSign * portalState.dragProgress * 18f
                            scaleX = liftScale
                            scaleY = liftScale
                            cameraDistance = 12f * density.density
                        }
                ) {
                    if (portalState.itemCount > 2) {
                        Box(
                            modifier = Modifier
                                .size(width = 232.dp, height = 132.dp)
                                .graphicsLayer {
                                    rotationZ = -5f
                                    translationX = -16f
                                    translationY = -12f
                                }
                                .clip(RoundedCornerShape(14.dp))
                                .background(if (isLight) Color(0xDCE2E8F0) else Color(0xCC1E293B))
                        )
                    }
                    if (portalState.itemCount > 1) {
                        Box(
                            modifier = Modifier
                                .size(width = 232.dp, height = 132.dp)
                                .graphicsLayer {
                                    rotationZ = 4f
                                    translationX = 14f
                                    translationY = -7f
                                }
                                .clip(RoundedCornerShape(14.dp))
                                .background(if (isLight) Color(0xEEF1F5F9) else Color(0xDD233147))
                        )
                    }

                    Box(
                        modifier = Modifier
                            .size(width = 236.dp, height = 136.dp)
                            .shadow(22.dp, RoundedCornerShape(14.dp))
                            .clip(RoundedCornerShape(14.dp))
                            .background(
                                Brush.linearGradient(
                                    colors = if (isLight) listOf(Color(0xF8FFFFFF), Color(0xF0EDF4FF))
                                    else listOf(Color(0xF2121B29), Color(0xEC1E2D45))
                                )
                            )
                            .border(
                                width = 1.4.dp,
                                brush = Brush.linearGradient(listOf(Color(0xFFFFFFFF), Color(0xFF38F3FF), Color(0xFFFF2E93))),
                                shape = RoundedCornerShape(14.dp)
                            )
                            .padding(12.dp)
                    ) {
                        Row(
                            modifier = Modifier.fillMaxSize(),
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Box(
                                modifier = Modifier
                                    .size(72.dp)
                                    .clip(RoundedCornerShape(10.dp))
                                    .background(Color(0xFF0F172A)),
                                contentAlignment = Alignment.Center
                            ) {
                                if (!portalState.previewUri.isNullOrBlank()) {
                                    AsyncImage(
                                        model = portalState.previewUri,
                                        contentDescription = null,
                                        contentScale = ContentScale.Crop,
                                        modifier = Modifier.fillMaxSize()
                                    )
                                } else {
                                    Icon(Icons.Default.Description, contentDescription = null, tint = Color(0xFF38F3FF), modifier = Modifier.size(28.dp))
                                }
                            }
                            Spacer(modifier = Modifier.width(12.dp))
                            Column(modifier = Modifier.weight(1f)) {
                                Text(
                                    text = portalState.fileName.ifBlank { "Selected Payload" },
                                    fontSize = 14.sp,
                                    fontWeight = FontWeight.Bold,
                                    maxLines = 1,
                                    overflow = TextOverflow.Ellipsis,
                                    color = if (isLight) Color(0xFF0F172A) else Color.White
                                )
                                Text(
                                    text = if (portalState.itemCount > 1) "${portalState.itemCount} items • Release past edge" else "Release past edge to beam",
                                    fontSize = 11.sp,
                                    maxLines = 1,
                                    overflow = TextOverflow.Ellipsis,
                                    color = if (isLight) Color(0xFF475569) else Color(0xFF94A3B8)
                                )
                            }
                        }

                        if (portalState.itemCount > 1) {
                            Box(
                                modifier = Modifier
                                    .align(Alignment.TopEnd)
                                    .clip(CircleShape)
                                    .background(Color(0xFF0A84FF))
                                    .padding(horizontal = 7.dp, vertical = 2.dp)
                            ) {
                                Text(
                                    text = "${portalState.itemCount}",
                                    fontSize = 10.5.sp,
                                    fontWeight = FontWeight.Bold,
                                    color = Color.White
                                )
                            }
                        }
                    }
                }
            }
        }

        // Phase 3 & 4: Incoming 3D RotateY Peel & Spring Landing Card
        if (cardOpacity > 0.01f) {
            Box(
                modifier = Modifier
                    .fillMaxSize()
                    .padding(16.dp)
            ) {
                val cardW = 246.dp
                val cardH = 148.dp
                val xPx = with(density) { (cardPosXNorm * 320f).dp.toPx() - (cardW.toPx() * 0.5f) }
                val yPx = with(density) { (cardPosYNorm * 640f).dp.toPx() - (cardH.toPx() * 0.5f) }

                val decodedBmp = remember(portalState.thumbBase64) {
                    if (!portalState.thumbBase64.isNullOrBlank()) {
                        try {
                            val bytes = Base64.decode(portalState.thumbBase64, Base64.DEFAULT)
                            BitmapFactory.decodeByteArray(bytes, 0, bytes.size)?.asImageBitmap()
                        } catch (_: Exception) {
                            null
                        }
                    } else null
                }

                Box(
                    modifier = Modifier
                        .offset { IntOffset(xPx.roundToInt().coerceIn(-180, 700), yPx.roundToInt().coerceIn(40, 1400)) }
                        .size(width = cardW, height = cardH)
                        .graphicsLayer {
                            rotationY = cardRotateY
                            scaleX = cardScale
                            scaleY = cardScale
                            alpha = cardOpacity
                            cameraDistance = 12f * density.density
                        }
                        .shadow(20.dp, RoundedCornerShape(14.dp))
                        .clip(RoundedCornerShape(14.dp))
                        .background(
                            Brush.linearGradient(
                                colors = if (isLight) listOf(Color(0xF6FFFFFF), Color(0xEAF2F7FF))
                                else listOf(Color(0xEE111926), Color(0xE81C2A40))
                            )
                        )
                        .border(
                            width = 1.4.dp,
                            brush = Brush.linearGradient(listOf(Color(0xFF38F3FF), Color(0xFFFF2E93), Color(0xFF8B5CF6))),
                            shape = RoundedCornerShape(14.dp)
                        )
                        .padding(12.dp)
                ) {
                    Row(
                        modifier = Modifier.fillMaxSize(),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Box(
                            modifier = Modifier
                                .size(78.dp)
                                .clip(RoundedCornerShape(10.dp))
                                .background(Color(0xFF0F172A)),
                            contentAlignment = Alignment.Center
                        ) {
                            when {
                                decodedBmp != null -> {
                                    Image(
                                        bitmap = decodedBmp,
                                        contentDescription = null,
                                        contentScale = ContentScale.Crop,
                                        modifier = Modifier.fillMaxSize()
                                    )
                                }
                                !portalState.previewUri.isNullOrBlank() -> {
                                    AsyncImage(
                                        model = portalState.previewUri,
                                        contentDescription = null,
                                        contentScale = ContentScale.Crop,
                                        modifier = Modifier.fillMaxSize()
                                    )
                                }
                                else -> {
                                    val icon = when (portalState.fileCategory.uppercase()) {
                                        "PHOTOS", "PHOTO" -> Icons.Default.Image
                                        "VIDEOS", "VIDEO" -> Icons.Default.PlayArrow
                                        "FOLDERS", "FOLDER" -> Icons.Default.Folder
                                        else -> Icons.Default.Description
                                    }
                                    Icon(icon, contentDescription = null, tint = Color(0xFF38F3FF), modifier = Modifier.size(30.dp))
                                }
                            }
                        }

                        Spacer(modifier = Modifier.width(12.dp))

                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = portalState.fileName.ifBlank { "Incoming Beam" },
                                fontSize = 14.sp,
                                fontWeight = FontWeight.Bold,
                                maxLines = 1,
                                overflow = TextOverflow.Ellipsis,
                                color = if (isLight) Color(0xFF0F172A) else Color.White
                            )
                            Text(
                                text = if (portalState.itemCount > 1) {
                                    "${portalState.itemCount} items • ${portalState.sourceDeviceName.ifBlank { "Windows PC" }}"
                                } else {
                                    "From ${portalState.sourceDeviceName.ifBlank { "Windows PC" }}"
                                },
                                fontSize = 11.5.sp,
                                maxLines = 1,
                                overflow = TextOverflow.Ellipsis,
                                color = if (isLight) Color(0xFF475569) else Color(0xFF94A3B8)
                            )
                            if (portalState.bulkProgress > 0.02f && portalState.bulkProgress < 0.99f) {
                                Spacer(modifier = Modifier.size(6.dp))
                                CircularProgressIndicator(
                                    progress = { portalState.bulkProgress },
                                    modifier = Modifier.size(18.dp),
                                    strokeWidth = 2.4.dp,
                                    color = Color(0xFF38F3FF)
                                )
                            }
                        }
                    }

                    if (portalState.itemCount > 1) {
                        Box(
                            modifier = Modifier
                                .align(Alignment.TopEnd)
                                .clip(CircleShape)
                                .background(Color(0xFF0A84FF))
                                .padding(horizontal = 7.dp, vertical = 2.dp)
                        ) {
                            Text(
                                text = "${portalState.itemCount}",
                                fontSize = 10.5.sp,
                                fontWeight = FontWeight.Bold,
                                color = Color.White
                            )
                        }
                    }
                }
            }
        }

        // FPS & Frame-Time HUD (Debug Mode)
        if (labConfig.debugHudEnabled && fpsText.isNotEmpty()) {
            Box(
                modifier = Modifier
                    .align(Alignment.TopStart)
                    .statusBarsPadding()
                    .padding(start = 14.dp, top = 8.dp)
                    .clip(RoundedCornerShape(10.dp))
                    .background(Color(0xCC0B1018))
                    .border(1.dp, Color(0x9938F3FF), RoundedCornerShape(10.dp))
                    .padding(horizontal = 10.dp, vertical = 5.dp)
            ) {
                Text(
                    text = fpsText,
                    fontFamily = FontFamily.Monospace,
                    fontSize = 11.sp,
                    fontWeight = FontWeight.SemiBold,
                    color = Color(0xFF38F3FF)
                )
            }
        }
    }
}
