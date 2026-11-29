package com.example.portal

/**
 * Live tunable parameters for Animation Lab & Calibration Mode on Android.
 * Matches Windows AnimationLabConfig defaults 1:1.
 */
data class AnimationLabConfig(
    val waveDurationMs: Int = 750,
    val refractionStrength: Float = 0.035f,
    val chromaticSplit: Float = 0.014f,
    val edgeBloomIntensity: Float = 0.95f,
    val springStiffness: Float = 260f,
    val springDamping: Float = 22f,
    val edgeOrientation: EdgeOrientation = EdgeOrientation.PHONE_LEFT_PC_RIGHT,
    val debugHudEnabled: Boolean = false,
    val simulatedDragProgress: Float = 0f
)
