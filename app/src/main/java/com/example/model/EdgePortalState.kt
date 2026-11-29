package com.example.model

import java.util.Locale

enum class PortalPhase {
    IDLE,
    PAIR_IGNITE,
    DRAG_EDGE,
    DRAG_CANCEL,
    BEZEL_CROSS,
    TRANSFERRING,
    COMPLETED
}

enum class PortalEdge {
    LEFT,
    RIGHT,
    TOP
}

/**
 * Real-time synchronized cross-device bezel portal state shared over UDP 8989
 * (`BEAMDROP_PORTAL|...`) between Android and Windows at 60-120fps.
 */
data class EdgePortalState(
    val isActive: Boolean = false,
    val phase: PortalPhase = PortalPhase.IDLE,
    val edge: PortalEdge = PortalEdge.RIGHT,
    val normalizedY: Float = 0.5f,
    val dragProgress: Float = 0f,
    val velocity: Float = 0f,
    val fileName: String = "",
    val fileCategory: String = "FILE",
    val previewUri: String? = null,
    val sourceDeviceName: String = "",
    val targetDeviceName: String = "",
    val sessionId: String = "",
    val isOutgoing: Boolean = true,
    val timestampMs: Long = 0L,
    val itemCount: Int = 1,
    val bulkProgress: Float = 0f,
    val scheduledDelayMs: Long = 0L,
    val thumbBase64: String? = null
) {
    fun toPortalWirePacket(): String {
        val safeSession = sessionId.ifBlank { "portal_${timestampMs % 100000}" }.replace("|", "_")
        val safeSrc = sourceDeviceName.ifBlank { "Android_Peer" }.replace("|", "_")
        val safeDst = targetDeviceName.ifBlank { "Windows_PC" }.replace("|", "_")
        val safeFile = fileName.replace("|", "_").ifBlank { "Item" }
        val safeCat = fileCategory.replace("|", "_").ifBlank { "FILE" }
        val clampedY = normalizedY.coerceIn(0.05f, 0.95f)
        val clampedProg = dragProgress.coerceIn(0f, 1f)
        return String.format(
            Locale.US,
            "BEAMDROP_PORTAL|%s|%s|%s|%s|%s|%.4f|%.4f|%.2f|%s|%s",
            safeSession,
            safeSrc,
            safeDst,
            phase.name,
            edge.name,
            clampedY,
            clampedProg,
            velocity,
            safeFile,
            safeCat
        )
    }

    companion object {
        fun fromPortalWirePacket(raw: String, localDeviceName: String): EdgePortalState? {
            if (!raw.startsWith("BEAMDROP_PORTAL|")) return null
            val parts = raw.split("|")
            if (parts.size < 10) return null

            val sessionId = parts[1]
            val srcDev = parts[2]
            val dstDev = parts[3]
            val phase = try {
                PortalPhase.valueOf(parts[4].uppercase(Locale.US))
            } catch (_: Exception) {
                return null
            }
            val edge = try {
                PortalEdge.valueOf(parts[5].uppercase(Locale.US))
            } catch (_: Exception) {
                PortalEdge.RIGHT
            }
            val normY = parts[6].toFloatOrNull()?.coerceIn(0.05f, 0.95f) ?: 0.5f
            val progress = parts[7].toFloatOrNull()?.coerceIn(0f, 1f) ?: 0f
            val velocity = parts[8].toFloatOrNull() ?: 0f
            val fileName = parts[9]
            val category = parts.getOrNull(10).orEmpty().ifBlank { "FILE" }
            val active = phase != PortalPhase.IDLE && phase != PortalPhase.DRAG_CANCEL && phase != PortalPhase.COMPLETED
            val outgoing = srcDev.equals(localDeviceName, ignoreCase = true)

            return EdgePortalState(
                isActive = active,
                phase = phase,
                edge = edge,
                normalizedY = normY,
                dragProgress = progress,
                velocity = velocity,
                fileName = fileName,
                fileCategory = category,
                sourceDeviceName = srcDev,
                targetDeviceName = dstDev,
                sessionId = sessionId,
                isOutgoing = outgoing,
                timestampMs = System.currentTimeMillis()
            )
        }
    }
}
