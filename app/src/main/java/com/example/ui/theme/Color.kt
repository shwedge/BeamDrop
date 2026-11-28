package com.example.ui.theme

import androidx.compose.runtime.Composable
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.graphics.Color

// Neutral Dark Obsidian used for dark overlays & scrims (always dark)
val CyberBlack = Color(0xFF0A0D12)

// Snapshot-reactive Apple Liquid Glass Surface & Typography Palette (adapts dynamically to Light / Dark / System)
val DeepNavy: Color get() = ActiveBeamThemeState.current.deepNavyColor
val CardNavy: Color get() = ActiveBeamThemeState.current.cardBaseColor
val SurfaceElevated: Color get() = ActiveBeamThemeState.current.surfaceElevatedColor
val BorderSubtle: Color get() = ActiveBeamThemeState.current.cardBorderColor

// Apple Liquid Glass Accents (System Blue + Crystal Specular)
val ElectricCyan: Color get() = ActiveBeamThemeState.current.primaryAccent
val NeonTeal: Color get() = ActiveBeamThemeState.current.secondaryAccent
val RadiantPurple: Color get() = ActiveBeamThemeState.current.primaryAccent
val DeepViolet: Color get() = ActiveBeamThemeState.current.primaryAccent
val SolarAmber: Color get() = Color(0xFFE5F0FF)
val VividBlue: Color get() = ActiveBeamThemeState.current.primaryAccent

// Dynamic Contrast Typography (Light Mode: crisp Slate/Obsidian; Dark Mode: frosted White/Slate)
val TextPrimary: Color get() = ActiveBeamThemeState.current.textPrimary
val TextSecondary: Color get() = ActiveBeamThemeState.current.textSecondary
val TextTertiary: Color get() = ActiveBeamThemeState.current.textTertiary

// Status
val SuccessGreen = Color(0xFF34D399)
val WarningOrange = Color(0xFFFBBF24)
val ErrorRed = Color(0xFFF87171)
val CoralRed = Color(0xFFFB7185)

/**
 * Unified Apple Liquid Glass visual state shared across all Compose screens and Canvas layers.
 * Automatically tracks System, Dark, and Light appearance modes.
 */
data class BeamVisualTheme(
    val themeMode: String = "System",
    val colorName: String = "Liquid Glass",
    val isIos26ClearMode: Boolean = true,
    val isLightMode: Boolean = false,
    val primaryAccent: Color = Color(0xFF0A84FF),
    val secondaryAccent: Color = Color(0xFF64D2FF),
    val deepNavyColor: Color = Color(0xFF12161F),
    val cardBaseColor: Color = Color(0xFF181D27),
    val surfaceElevatedColor: Color = Color(0xFF232A38),
    val pillBaseColor: Color = Color(0xFF222938),
    val cardBorderColor: Color = Color(0xFF334155),
    val textPrimary: Color = Color(0xFFF8FAFC),
    val textSecondary: Color = Color(0xFFCBD5E1),
    val textTertiary: Color = Color(0xFF94A3B8),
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

    private var cachedSystemDark: Boolean = true

    fun update(themeMode: String, colorTheme: String, isSystemDark: Boolean? = null) {
        if (isSystemDark != null) {
            cachedSystemDark = isSystemDark
        }
        val effectiveSystemDark = isSystemDark ?: cachedSystemDark
        val isLight = when {
            themeMode.equals("Light", ignoreCase = true) -> true
            themeMode.equals("Dark", ignoreCase = true) -> false
            else -> !effectiveSystemDark
        }
        val isIosClear = !isLight

        val primary = if (isLight) Color(0xFF007AFF) else Color(0xFF0A84FF)
        val secondary = if (isLight) Color(0xFF5AC8FA) else Color(0xFF64D2FF)

        val finalBackdrop = if (isLight) {
            listOf(
                Color(0xFFF2F5F9),
                Color(0xFFEBF0F7),
                Color(0xFFEEF2F8),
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

        val deepBg = if (isLight) Color(0xFFE8EDF4) else Color(0xFF12161F)
        val cardBase = if (isLight) Color(0xFFFFFFFF) else Color(0xFF181D27)
        val elevated = if (isLight) Color(0xFFEFF3F8) else Color(0xFF232A38)
        val pillBase = if (isLight) Color(0xFFE4ECF4) else Color(0xFF222938)
        val border = if (isLight) Color(0xFFCBD5E1) else Color(0xFF334155)
        val txtPrimary = if (isLight) Color(0xFF0F172A) else Color(0xFFF8FAFC)
        val txtSecondary = if (isLight) Color(0xFF475569) else Color(0xFFCBD5E1)
        val txtTertiary = if (isLight) Color(0xFF64748B) else Color(0xFF94A3B8)

        current = BeamVisualTheme(
            themeMode = themeMode,
            colorName = "Liquid Glass",
            isIos26ClearMode = isIosClear,
            isLightMode = isLight,
            primaryAccent = primary,
            secondaryAccent = secondary,
            deepNavyColor = deepBg,
            cardBaseColor = cardBase,
            surfaceElevatedColor = elevated,
            pillBaseColor = pillBase,
            cardBorderColor = border,
            textPrimary = txtPrimary,
            textSecondary = txtSecondary,
            textTertiary = txtTertiary,
            glassWhiteFrostAlpha = if (isLight) 0.78f else 0.14f,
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
