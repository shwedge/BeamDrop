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
import androidx.compose.animation.expandVertically
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.shrinkVertically
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.Computer
import androidx.compose.material.icons.filled.PhoneAndroid
import androidx.compose.material.icons.filled.TabletAndroid
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.example.model.DeviceType
import com.example.model.SharableItem
import com.example.model.TransferState
import com.example.ui.theme.ActiveBeamThemeState
import com.example.ui.theme.ElectricCyan
import com.example.ui.theme.ErrorRed
import com.example.ui.theme.TextPrimary
import com.example.ui.theme.TextSecondary
import kotlinx.coroutines.delay
import java.io.File
import kotlin.math.roundToInt

data class TransferCompletionInfo(
    val title: String,
    val subtitle: String,
    val fileName: String,
    val sizeBytes: Long,
    val savedFile: File? = null,
    val isReceived: Boolean = true
)

/**
 * Apple Liquid Glass Floating Transfer Capsule.
 * Displays active file transfer progress with diagonal specular sheen, speed,
 * percentage badge, and instant cancel control across Light & Dark themes.
 */
@Composable
fun DiscreetTransferProgressIndicator(
    transferState: TransferState,
    onCancelTransfer: () -> Unit,
    onDismissCompleted: () -> Unit,
    modifier: Modifier = Modifier
) {
    val activeTheme = ActiveBeamThemeState.current
    val isLight = activeTheme.isLightMode
    val accent = activeTheme.primaryAccent
    val secondary = activeTheme.secondaryAccent

    LaunchedEffect(transferState) {
        when (transferState) {
            is TransferState.Completed -> {
                onDismissCompleted()
            }
            is TransferState.Failed -> {
                delay(2400)
                onDismissCompleted()
            }
            else -> {}
        }
    }

    val isVisible = when (transferState) {
        is TransferState.TouchGestureActive,
        is TransferState.HandshakeReady,
        is TransferState.Transferring,
        is TransferState.Failed -> true
        is TransferState.Idle,
        is TransferState.SearchingPeers,
        is TransferState.Completed -> false
    }

    val headerLabel = when (transferState) {
        is TransferState.Transferring -> "Syncing with ${transferState.peer.name}"
        is TransferState.HandshakeReady -> "Connecting with ${transferState.peer.name}"
        is TransferState.TouchGestureActive -> "Beaming to ${transferState.peerName}"
        is TransferState.Failed -> "Transfer Issue"
        else -> ""
    }

    val fileTitle = when (transferState) {
        is TransferState.Transferring -> transferState.currentItem.title
        is TransferState.HandshakeReady -> transferState.stagedItems.firstOrNull()?.title ?: "Preparing transfer..."
        is TransferState.TouchGestureActive -> transferState.peerName
        is TransferState.Failed -> transferState.reason
        else -> ""
    }

    val speedLabel = when (transferState) {
        is TransferState.Transferring -> {
            val mbPerSec = transferState.speedMbps.coerceAtLeast(0.1f)
            String.format(java.util.Locale.US, "%.1f MB/s", mbPerSec)
        }
        else -> ""
    }

    val targetProgress = when (transferState) {
        is TransferState.Transferring -> transferState.progress.coerceIn(0.02f, 1f)
        is TransferState.HandshakeReady -> 0.08f
        is TransferState.TouchGestureActive -> 0.05f
        is TransferState.Failed -> 1f
        else -> 0f
    }

    val isError = transferState is TransferState.Failed

    val animatedProgress by animateFloatAsState(
        targetValue = targetProgress,
        animationSpec = tween(durationMillis = 200, easing = FastOutSlowInEasing),
        label = "liquid_capsule_progress"
    )

    val percentText = "${(animatedProgress * 100f).roundToInt().coerceIn(0, 100)}%"

    val infiniteTransition = rememberInfiniteTransition(label = "capsule_glass_sheen")
    val sheenOffset by infiniteTransition.animateFloat(
        initialValue = -0.35f,
        targetValue = 1.35f,
        animationSpec = infiniteRepeatable(
            animation = tween(durationMillis = 1550, easing = LinearEasing),
            repeatMode = RepeatMode.Restart
        ),
        label = "sheen_sweep"
    )
    val pulseAlpha by infiniteTransition.animateFloat(
        initialValue = 0.45f,
        targetValue = 1.0f,
        animationSpec = infiniteRepeatable(
            animation = tween(durationMillis = 700, easing = FastOutSlowInEasing),
            repeatMode = RepeatMode.Reverse
        ),
        label = "pulse_dot"
    )

    AnimatedVisibility(
        visible = isVisible,
        enter = expandVertically(expandFrom = Alignment.Top, animationSpec = tween(220)) + fadeIn(tween(200)),
        exit = shrinkVertically(shrinkTowards = Alignment.Top, animationSpec = tween(220)) + fadeOut(tween(180)),
        modifier = modifier
    ) {
        Box(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 14.dp, vertical = 6.dp)
                .glassLiquidCard(
                    cornerRadius = 18.dp,
                    tintColor = accent,
                    secondaryTint = secondary,
                    baseColor = activeTheme.cardBaseColor,
                    baseAlpha = if (isLight) 0.94f else 0.78f
                )
                .testTag("discreet_transfer_progress_indicator")
        ) {
            // Diagonal optical sheen highlight gliding across the capsule
            Box(
                modifier = Modifier
                    .matchParentSize()
                    .clip(RoundedCornerShape(18.dp))
            ) {
                Box(
                    modifier = Modifier
                        .offset { IntOffset((sheenOffset * 700f).roundToInt(), 0) }
                        .width(90.dp)
                        .fillMaxHeight()
                        .background(
                            Brush.horizontalGradient(
                                colors = listOf(
                                    Color.Transparent,
                                    Color.White.copy(alpha = if (isLight) 0.45f else 0.14f),
                                    Color.Transparent
                                )
                            )
                        )
                )
            }

            Column(
                modifier = Modifier
                    .fillMaxWidth()
                    .padding(horizontal = 14.dp, vertical = 11.dp)
            ) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Box(
                        modifier = Modifier
                            .size(8.dp)
                            .alpha(if (isError) 1f else pulseAlpha)
                            .clip(CircleShape)
                            .background(if (isError) ErrorRed else accent)
                    )

                    Spacer(modifier = Modifier.width(9.dp))

                    Column(modifier = Modifier.weight(1f)) {
                        Text(
                            text = headerLabel,
                            fontSize = 12.sp,
                            fontWeight = FontWeight.SemiBold,
                            color = if (isError) ErrorRed else TextPrimary,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis
                        )
                        Text(
                            text = fileTitle,
                            fontSize = 11.sp,
                            color = TextSecondary,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis
                        )
                    }

                    if (!isError && speedLabel.isNotEmpty()) {
                        Spacer(modifier = Modifier.width(6.dp))
                        Text(
                            text = speedLabel,
                            fontSize = 11.sp,
                            fontWeight = FontWeight.SemiBold,
                            color = TextSecondary
                        )
                    }

                    if (!isError) {
                        Spacer(modifier = Modifier.width(6.dp))
                        Box(
                            modifier = Modifier
                                .clip(RoundedCornerShape(10.dp))
                                .background(activeTheme.pillBaseColor)
                                .border(0.8.dp, activeTheme.cardBorderColor, RoundedCornerShape(10.dp))
                                .padding(horizontal = 7.dp, vertical = 2.dp)
                        ) {
                            Text(
                                text = percentText,
                                fontSize = 10.5.sp,
                                fontWeight = FontWeight.Bold,
                                color = TextPrimary
                            )
                        }
                    }

                    Spacer(modifier = Modifier.width(8.dp))

                    Box(
                        modifier = Modifier
                            .size(24.dp)
                            .clip(CircleShape)
                            .background(ErrorRed.copy(alpha = if (isLight) 0.14f else 0.22f))
                            .clickable {
                                if (isError) onDismissCompleted() else onCancelTransfer()
                            }
                            .testTag(if (isError) "dismiss_failed_btn" else "cancel_beam_btn"),
                        contentAlignment = Alignment.Center
                    ) {
                        Icon(
                            imageVector = Icons.Default.Close,
                            contentDescription = "Cancel Transfer",
                            tint = ErrorRed,
                            modifier = Modifier.size(13.dp)
                        )
                    }
                }

                Spacer(modifier = Modifier.height(8.dp))

                // Sleek Liquid Glass progress bar
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .height(4.dp)
                        .clip(CircleShape)
                        .background(if (isLight) Color(0x1A0F172A) else Color.White.copy(alpha = 0.12f))
                        .testTag("discreet_progress_bar")
                ) {
                    Box(
                        modifier = Modifier
                            .fillMaxHeight()
                            .fillMaxWidth(animatedProgress.coerceIn(0.02f, 1f))
                            .clip(CircleShape)
                            .background(
                                if (isError) {
                                    Brush.horizontalGradient(listOf(ErrorRed, ErrorRed))
                                } else {
                                    Brush.horizontalGradient(
                                        colors = listOf(accent, secondary)
                                    )
                                }
                            )
                    )
                }
            }
        }
    }
}

/**
 * Non-blocking Apple Liquid Glass Completion Toast Banner for Android.
 * Appears smoothly after receiving/sending finishes without asking "Save As".
 */
@Composable
fun TransferCompletionToastBanner(
    info: TransferCompletionInfo?,
    onOpenFile: (File) -> Unit,
    onDismiss: () -> Unit,
    modifier: Modifier = Modifier
) {
    val activeTheme = ActiveBeamThemeState.current
    val isLight = activeTheme.isLightMode
    val accent = activeTheme.primaryAccent

    LaunchedEffect(info) {
        if (info != null) {
            delay(5200L)
            onDismiss()
        }
    }

    AnimatedVisibility(
        visible = info != null,
        enter = expandVertically(expandFrom = Alignment.Top, animationSpec = tween(240)) + fadeIn(tween(220)),
        exit = shrinkVertically(shrinkTowards = Alignment.Top, animationSpec = tween(220)) + fadeOut(tween(180)),
        modifier = modifier
    ) {
        if (info != null) {
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .padding(horizontal = 14.dp, vertical = 6.dp)
                    .glassLiquidCard(
                        cornerRadius = 18.dp,
                        tintColor = accent,
                        secondaryTint = activeTheme.secondaryAccent,
                        baseColor = activeTheme.cardBaseColor,
                        baseAlpha = if (isLight) 0.96f else 0.86f
                    )
                    .padding(horizontal = 14.dp, vertical = 10.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                Box(
                    modifier = Modifier
                        .size(28.dp)
                        .clip(CircleShape)
                        .background(accent.copy(alpha = if (isLight) 0.14f else 0.22f)),
                    contentAlignment = Alignment.Center
                ) {
                    Icon(
                        imageVector = Icons.Default.Check,
                        contentDescription = null,
                        tint = accent,
                        modifier = Modifier.size(16.dp)
                    )
                }

                Spacer(modifier = Modifier.width(10.dp))

                Column(modifier = Modifier.weight(1f)) {
                    Text(
                        text = info.title,
                        fontSize = 12.5.sp,
                        fontWeight = FontWeight.Bold,
                        color = TextPrimary,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                    Text(
                        text = "${info.fileName} • ${SharableItem.formatFileSize(info.sizeBytes)} • ${info.subtitle}",
                        fontSize = 11.sp,
                        color = TextSecondary,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                }

                if (info.isReceived && info.savedFile != null && info.savedFile.exists()) {
                    Spacer(modifier = Modifier.width(8.dp))
                    Box(
                        modifier = Modifier
                            .clip(RoundedCornerShape(10.dp))
                            .background(accent)
                            .clickable {
                                onOpenFile(info.savedFile)
                                onDismiss()
                            }
                            .padding(horizontal = 10.dp, vertical = 5.dp)
                    ) {
                        Text(
                            text = "Open",
                            fontSize = 11.sp,
                            fontWeight = FontWeight.SemiBold,
                            color = Color.White
                        )
                    }
                }

                Spacer(modifier = Modifier.width(6.dp))

                Icon(
                    imageVector = Icons.Default.Close,
                    contentDescription = "Dismiss",
                    tint = TextSecondary,
                    modifier = Modifier
                        .size(18.dp)
                        .clickable { onDismiss() }
                )
            }
        }
    }
}

@Composable
fun ActiveBeamSheet(
    transferState: TransferState,
    onCancelTransfer: () -> Unit,
    onDismissCompleted: () -> Unit,
    onOpenFile: () -> Unit = {},
    modifier: Modifier = Modifier
) {
    DiscreetTransferProgressIndicator(
        transferState = transferState,
        onCancelTransfer = onCancelTransfer,
        onDismissCompleted = onDismissCompleted,
        modifier = modifier
    )
}

@Composable
fun DevicePill(
    name: String,
    type: DeviceType,
    tint: Color
) {
    Column(
        horizontalAlignment = Alignment.CenterHorizontally
    ) {
        GlassLiquidIconOrb(
            size = 44.dp,
            cornerRadius = 22.dp,
            tintColor = tint,
            secondaryColor = ElectricCyan
        ) {
            Icon(
                imageVector = when (type) {
                    DeviceType.PHONE -> Icons.Default.PhoneAndroid
                    DeviceType.TABLET -> Icons.Default.TabletAndroid
                    else -> Icons.Default.Computer
                },
                contentDescription = name,
                tint = ActiveBeamThemeState.current.primaryAccent,
                modifier = Modifier.size(22.dp)
            )
        }
        Spacer(modifier = Modifier.height(4.dp))
        Text(
            text = name,
            fontSize = 11.sp,
            color = TextPrimary,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis
        )
    }
}
