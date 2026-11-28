package com.example.ui.theme

import android.app.Activity
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.SideEffect
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.LocalView
import androidx.core.view.WindowCompat

private val BeamDarkColorScheme = darkColorScheme(
    primary = Color(0xFF0A84FF),
    onPrimary = Color.White,
    primaryContainer = Color(0xFF1E3A5F),
    onPrimaryContainer = Color(0xFFF8FAFC),
    secondary = Color(0xFF64D2FF),
    onSecondary = Color(0xFF0A0D12),
    secondaryContainer = Color(0xFF181D27),
    onSecondaryContainer = Color(0xFFF8FAFC),
    tertiary = Color(0xFF0A84FF),
    onTertiary = Color.White,
    background = Color(0xFF0A0D12),
    onBackground = Color(0xFFF8FAFC),
    surface = Color(0xFF12161F),
    onSurface = Color(0xFFF8FAFC),
    surfaceVariant = Color(0xFF181D27),
    onSurfaceVariant = Color(0xFFCBD5E1),
    outline = Color(0xFF334155),
    surfaceContainerLow = Color(0xFF181D27),
    surfaceContainer = Color(0xFF232A38)
)

private val BeamLightColorScheme = lightColorScheme(
    primary = Color(0xFF007AFF),
    onPrimary = Color.White,
    primaryContainer = Color(0xFFDBEAFE),
    onPrimaryContainer = Color(0xFF0F172A),
    secondary = Color(0xFF5AC8FA),
    onSecondary = Color(0xFF0F172A),
    secondaryContainer = Color(0xFFFFFFFF),
    onSecondaryContainer = Color(0xFF0F172A),
    tertiary = Color(0xFF007AFF),
    onTertiary = Color.White,
    background = Color(0xFFF2F5F9),
    onBackground = Color(0xFF0F172A),
    surface = Color(0xFFE8EDF4),
    onSurface = Color(0xFF0F172A),
    surfaceVariant = Color(0xFFFFFFFF),
    onSurfaceVariant = Color(0xFF475569),
    outline = Color(0xFFCBD5E1),
    surfaceContainerLow = Color(0xFFFFFFFF),
    surfaceContainer = Color(0xFFEFF3F8)
)

@Composable
fun MyApplicationTheme(
    darkTheme: Boolean = isSystemInDarkTheme(),
    dynamicColor: Boolean = false,
    content: @Composable () -> Unit
) {
    val activeTheme = ActiveBeamThemeState.current
    val isLight = activeTheme.isLightMode
    val view = LocalView.current
    if (!view.isInEditMode) {
        SideEffect {
            val window = (view.context as Activity).window
            val barColor = (activeTheme.backdropStops.firstOrNull() ?: if (isLight) Color(0xFFF2F5F9) else CyberBlack).toArgb()
            window.statusBarColor = barColor
            window.navigationBarColor = barColor
            val controller = WindowCompat.getInsetsController(window, view)
            controller.isAppearanceLightStatusBars = isLight
            controller.isAppearanceLightNavigationBars = isLight
        }
    }

    MaterialTheme(
        colorScheme = if (isLight) BeamLightColorScheme else BeamDarkColorScheme,
        typography = Typography,
        content = content
    )
}
