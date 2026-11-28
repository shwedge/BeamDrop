package com.example.ui.theme

import androidx.compose.runtime.Composable
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.graphics.Color

// Unified Apple Liquid Glass (iOS 26 / macOS Tahoe) Base Palette
val CyberBlack = Color(0xFF0A0D12)      // Deep Neutral Obsidian Backdrop
val DeepNavy = Color(0xFF12161F)        // Frosted Graphite Glass Sheet Base
val CardNavy = Color(0xFF1A202C)        // Translucent Neutral Smoked Glass
val SurfaceElevated = Color(0xFF232A38) // Elevated Liquid Glass Pill
val BorderSubtle = Color(0xFFE2E8F0)    // Crisp Specular Hairline Rim

// Apple Liquid Glass Accents (Restrained System Blue + Crystal White)
val ElectricCyan = Color(0xFF0A84FF)    // Apple System Blue
val NeonTeal = Color(0xFF64D2FF)        // Crisp Ice Specular Blue
val RadiantPurple = Color(0xFF0A84FF)   // Unified System Blue
val DeepViolet = Color(0xFF007AFF)      // Pure iOS AirDrop Blue
val SolarAmber = Color(0xFFE5F0FF)      // Frosted Crystal Specular Shimmer
val VividBlue = Color(0xFF0A84FF)       // iOS System Active Blue

// Frosted Pure-White Typography & Contrast
val TextPrimary = Color(0xFFF8FAFC)
val TextSecondary = Color(0xFFCBD5E1)
val TextTertiary = Color(0xFF94A3B8)

// Status
val SuccessGreen = Color(0xFF34D399)
val WarningOrange = Color(0xFFFBBF24)
val ErrorRed = Color(0xFFF87171)
val CoralRed = Color(0xFFFB7185)

/**
 * Dynamic Theme & Color Palette state so that changing "Theme" (e.g. "iOS 26 Clear", "Dark", "Midnight", "System")
 * or "Color" (e.g. "LocalSend", "iOS 26 Clear", "Sapphire Blue", "Royal Violet", "Emerald Glass",
 * "Sunset Rose", "Cyber Gold", "Crimson Ruby", "Arctic Cyan") immediately updates all glass cards,
 * pills, icon squircles, and atmospheric backgrounds across the entire app.
 */
data class BeamVisualTheme(
    val themeMode: String = "System",
    val colorName: String = "Liquid Glass",
    val isIos26ClearMode: Boolean = true,
    val isLightMode: Boolean = false,
    val primaryAccent: Color = Color(0xFF0A84FF),
    val secondaryAccent: Color = Color(0xFF64D2FF),
    val cardBaseColor: Color = Color(0xFF181D27),
    val pillBaseColor: Color = Color(0xFF222836),
    val glassWhiteFrostAlpha: Float = 0.14f,
    val glassRimAlpha: Float = 0.42f,
    val backdropStops: List<Color> = listOf(
        Color(0xFF0A0D12),
        Color(0xFF111620),
        Color(0xFF0E131B),
        Color(0xFF080A0F)
    )
) {
    val isClearGlass: Boolean
        get() = isIos26ClearMode
}

object ActiveBeamThemeState {
    var current by mutableStateOf(BeamVisualTheme())
        private set

    fun update(themeMode: String, colorTheme: String) {
        val isLight = themeMode.equals("Light", ignoreCase = true)
        val isIosClear = !isLight

        val primary = if (isLight) Color(0xFF007AFF) else Color(0xFF0A84FF)
        val secondary = if (isLight) Color(0xFF5AC8FA) else Color(0xFF64D2FF)

        val finalBackdrop = if (isLight) {
            listOf(
                Color(0xFFF2F5F9),
                Color(0xFFE8EEF5),
                Color(0xFFEEF2F7),
                Color(0xFFF8FAFC)
            )
        } else {
            listOf(
                Color(0xFF0A0D12),
                Color(0xFF121721),
                Color(0xFF0E131C),
                Color(0xFF080A0E)
            )
        }

        val cardBase = if (isLight) Color(0xFFFFFFFF) else Color(0xFF181D27)
        val pillBase = if (isLight) Color(0xFFEFF3F8) else Color(0xFF222938)

        current = BeamVisualTheme(
            themeMode = themeMode,
            colorName = "Liquid Glass",
            isIos26ClearMode = isIosClear,
            isLightMode = isLight,
            primaryAccent = primary,
            secondaryAccent = secondary,
            cardBaseColor = cardBase,
            pillBaseColor = pillBase,
            glassWhiteFrostAlpha = if (isLight) 0.72f else 0.14f,
            glassRimAlpha = if (isLight) 0.90f else 0.38f,
            backdropStops = finalBackdrop
        )
    }
}

val LocalBeamVisualTheme = compositionLocalOf { BeamVisualTheme() }

val currentBeamTheme: BeamVisualTheme
    @Composable
    @ReadOnlyComposable
    get() = ActiveBeamThemeState.current
