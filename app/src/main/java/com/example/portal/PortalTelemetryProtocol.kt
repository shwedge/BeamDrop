package com.example.portal

import org.json.JSONObject
import kotlin.math.max
import kotlin.math.min

enum class TelemetryType {
    SYNC_PING,
    SYNC_PONG,
    PAIR_WAVE,
    DRAG_START,
    DRAG_UPDATE,
    DRAG_CANCEL,
    TRANSFER_COMMIT,
    TRANSFER_PROGRESS,
    TRANSFER_COMPLETE
}

enum class EdgeOrientation(val wireValue: String, val label: String) {
    PHONE_LEFT_PC_RIGHT("PHONE_LEFT_PC_RIGHT", "Phone Left -> PC Right"),
    PHONE_RIGHT_PC_LEFT("PHONE_RIGHT_PC_LEFT", "Phone Right -> PC Left");

    companion object {
        fun fromWire(value: String?): EdgeOrientation {
            return entries.firstOrNull { it.wireValue.equals(value, ignoreCase = true) } ?: PHONE_LEFT_PC_RIGHT
        }
    }
}

data class PortalTelemetryPacket(
    val type: TelemetryType,
    val sessionId: String = "",
    val timestampMs: Long = System.currentTimeMillis(),
    val edgeSide: String = EdgeOrientation.PHONE_LEFT_PC_RIGHT.wireValue,
    val senderIp: String = "",
    // NTP Sync
    val sampleIndex: Int = 0,
    val t1: Long = 0L,
    val t2: Long = 0L,
    val t3: Long = 0L,
    // Pair / Commit Timing
    val triggerAtMs: Long = 0L,
    val originYNorm: Float = 0.5f,
    // Drag / File Metadata
    val transferId: String = "",
    val yNorm: Float = 0.5f,
    val fileName: String = "",
    val fileType: String = "FILE",
    val itemCount: Int = 1,
    val aspectRatio: Float = 1f,
    val thumbWidth: Int = 0,
    val thumbHeight: Int = 0,
    val thumbBase64Webp: String = "",
    // Drag Progress & Velocity
    val edgeProgress: Float = 0f,
    val crossProgress: Float = 0f,
    val velocityXNorm: Float = 0f,
    val velocityYNorm: Float = 0f,
    // Bulk Progress
    val progress: Float = 0f,
    val savedFilePath: String = ""
) {
    fun toCompactJson(): String {
        val obj = JSONObject()
        obj.put("type", type.name)
        obj.put("sessionId", sessionId)
        obj.put("timestampMs", timestampMs)
        obj.put("edgeSide", edgeSide)

        when (type) {
            TelemetryType.SYNC_PING, TelemetryType.SYNC_PONG -> {
                obj.put("sampleIndex", sampleIndex)
                obj.put("t1", t1)
                obj.put("t2", t2)
                obj.put("t3", t3)
            }
            TelemetryType.PAIR_WAVE -> {
                obj.put("triggerAtMs", triggerAtMs)
                obj.put("originYNorm", originYNorm.toDouble())
            }
            TelemetryType.DRAG_START -> {
                val safeName = if (fileName.length > 56) fileName.take(53) + "..." else fileName
                obj.put("transferId", transferId)
                obj.put("yNorm", yNorm.toDouble())
                obj.put("fileName", safeName)
                obj.put("fileType", fileType)
                obj.put("itemCount", itemCount)
                obj.put("aspectRatio", aspectRatio.toDouble())
                obj.put("thumbWidth", thumbWidth)
                obj.put("thumbHeight", thumbHeight)
                obj.put("thumbBase64Webp", thumbBase64Webp)
                val rawJson = obj.toString()
                if (rawJson.toByteArray(Charsets.UTF_8).size > 1180) {
                    obj.put("thumbBase64Webp", "")
                    return obj.toString()
                }
                return rawJson
            }
            TelemetryType.DRAG_UPDATE -> {
                obj.put("transferId", transferId)
                obj.put("yNorm", yNorm.toDouble())
                obj.put("edgeProgress", edgeProgress.toDouble())
                obj.put("crossProgress", crossProgress.toDouble())
                obj.put("velocityXNorm", velocityXNorm.toDouble())
                obj.put("velocityYNorm", velocityYNorm.toDouble())
            }
            TelemetryType.DRAG_CANCEL -> {
                obj.put("transferId", transferId)
            }
            TelemetryType.TRANSFER_COMMIT -> {
                obj.put("transferId", transferId)
                obj.put("triggerAtMs", triggerAtMs)
                obj.put("yNorm", yNorm.toDouble())
                obj.put("velocityXNorm", velocityXNorm.toDouble())
                obj.put("velocityYNorm", velocityYNorm.toDouble())
            }
            TelemetryType.TRANSFER_PROGRESS, TelemetryType.TRANSFER_COMPLETE -> {
                obj.put("transferId", transferId)
                obj.put("progress", progress.toDouble())
                if (savedFilePath.isNotBlank()) obj.put("savedFilePath", savedFilePath)
            }
        }
        return obj.toString()
    }

    companion object {
        fun fromJson(raw: String, senderIp: String = ""): PortalTelemetryPacket? {
            if (!raw.startsWith("{")) return null
            return try {
                val obj = JSONObject(raw)
                val typeStr = obj.optString("type", "")
                val type = TelemetryType.valueOf(typeStr.uppercase())
                PortalTelemetryPacket(
                    type = type,
                    sessionId = obj.optString("sessionId", ""),
                    timestampMs = obj.optLong("timestampMs", 0L),
                    edgeSide = obj.optString("edgeSide", EdgeOrientation.PHONE_LEFT_PC_RIGHT.wireValue),
                    senderIp = senderIp,
                    sampleIndex = obj.optInt("sampleIndex", 0),
                    t1 = obj.optLong("t1", 0L),
                    t2 = obj.optLong("t2", 0L),
                    t3 = obj.optLong("t3", 0L),
                    triggerAtMs = obj.optLong("triggerAtMs", 0L),
                    originYNorm = obj.optDouble("originYNorm", 0.5).toFloat().coerceIn(0.05f, 0.95f),
                    transferId = obj.optString("transferId", ""),
                    yNorm = obj.optDouble("yNorm", 0.5).toFloat().coerceIn(0.02f, 0.98f),
                    fileName = obj.optString("fileName", "Payload"),
                    fileType = obj.optString("fileType", "FILE"),
                    itemCount = max(1, obj.optInt("itemCount", 1)),
                    aspectRatio = obj.optDouble("aspectRatio", 1.0).toFloat().coerceIn(0.35f, 2.8f),
                    thumbWidth = obj.optInt("thumbWidth", 0),
                    thumbHeight = obj.optInt("thumbHeight", 0),
                    thumbBase64Webp = obj.optString("thumbBase64Webp", ""),
                    edgeProgress = obj.optDouble("edgeProgress", 0.0).toFloat().coerceIn(0f, 1f),
                    crossProgress = obj.optDouble("crossProgress", 0.0).toFloat().coerceIn(0f, 1f),
                    velocityXNorm = obj.optDouble("velocityXNorm", 0.0).toFloat().coerceIn(-8f, 8f),
                    velocityYNorm = obj.optDouble("velocityYNorm", 0.0).toFloat().coerceIn(-8f, 8f),
                    progress = obj.optDouble("progress", 0.0).toFloat().coerceIn(0f, 1f),
                    savedFilePath = obj.optString("savedFilePath", "")
                )
            } catch (_: Exception) {
                null
            }
        }
    }
}

/**
 * Computes median NTP-style clockOffsetMs = ((t2 - t1) + (t3 - t4)) / 2
 * across 5 ping/pong exchanges so Android and Windows trigger within < 15ms.
 */
class NtpClockSyncEstimator {
    private val samplesByPeer = HashMap<String, MutableList<Long>>()
    private val medianOffsetByPeer = HashMap<String, Long>()

    @Synchronized
    fun recordSample(peerIp: String, t1: Long, t2: Long, t3: Long, t4: Long): Long {
        val offset = ((t2 - t1) + (t3 - t4)) / 2L
        val list = samplesByPeer.getOrPut(peerIp) { mutableListOf() }
        if (list.size >= 5) list.removeAt(0)
        list.add(offset)
        val sorted = list.sorted()
        val median = sorted[sorted.size / 2]
        medianOffsetByPeer[peerIp] = median
        return median
    }

    @Synchronized
    fun getClockOffsetMs(peerIp: String?): Long {
        if (peerIp.isNullOrBlank()) return 0L
        return medianOffsetByPeer[peerIp] ?: 0L
    }

    @Synchronized
    fun hasConfirmedSync(peerIp: String?): Boolean {
        if (peerIp.isNullOrBlank()) return false
        return medianOffsetByPeer.containsKey(peerIp)
    }

    fun scheduledTriggerTimeMs(peerIp: String?, leadMs: Long = 25L): Long {
        return System.currentTimeMillis() + getClockOffsetMs(peerIp) + leadMs
    }

    fun toLocalScheduledTimeMs(remoteTriggerAtMs: Long, senderIp: String?): Long {
        if (remoteTriggerAtMs <= 0L) return System.currentTimeMillis()
        val mapped = remoteTriggerAtMs - getClockOffsetMs(senderIp)
        val delta = mapped - System.currentTimeMillis()
        if (kotlin.math.abs(delta) <= 2500L) return mapped
        val rawDelta = remoteTriggerAtMs - System.currentTimeMillis()
        return if (kotlin.math.abs(rawDelta) <= 250L) remoteTriggerAtMs else (System.currentTimeMillis() + 12L)
    }
}
