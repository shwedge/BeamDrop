package com.example.portal

import android.util.Log
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.InetSocketAddress

/**
 * Dedicated UDP 8991 Control & Telemetry Side-Channel completely independent of TCP 8988 bulk bytes.
 * Streams high-frequency drag coordinates through a conflated coroutine channel (60-120Hz)
 * so UI/render pressure or transient Wi-Fi jitter never queues stale drag frames.
 */
class PortalTelemetryClient(
    private val localIpProvider: () -> String?
) {
    companion object {
        const val TELEMETRY_PORT = 8991
        private const val TAG = "BeamDropTelemetry"
    }

    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    val clockEstimator = NtpClockSyncEstimator()

    private val _incomingEvents = MutableSharedFlow<PortalTelemetryPacket>(extraBufferCapacity = 32)
    val incomingEvents: SharedFlow<PortalTelemetryPacket> = _incomingEvents.asSharedFlow()

    private val dragConflatedChannel = Channel<Pair<PortalTelemetryPacket, String>>(Channel.CONFLATED)

    @Volatile
    private var rxSocket: DatagramSocket? = null
    @Volatile
    private var txSocket: DatagramSocket? = null
    @Volatile
    private var isStarted = false

    fun start() {
        if (isStarted) return
        isStarted = true

        // 1. Dedicated non-blocking UDP 8991 listener
        scope.launch {
            while (isActive) {
                try {
                    val sock = DatagramSocket(null).apply {
                        reuseAddress = true
                        receiveBufferSize = 262144
                        bind(InetSocketAddress(TELEMETRY_PORT))
                    }
                    rxSocket = sock
                    val buf = ByteArray(65507)
                    while (isActive && !sock.isClosed) {
                        val packet = DatagramPacket(buf, buf.size)
                        sock.receive(packet)
                        val t4 = System.currentTimeMillis()
                        val senderIp = packet.address?.hostAddress.orEmpty()
                        if (senderIp == localIpProvider()) continue

                        val raw = String(packet.data, 0, packet.length, Charsets.UTF_8)
                        val parsed = PortalTelemetryPacket.fromJson(raw, senderIp) ?: continue

                        when (parsed.type) {
                            TelemetryType.SYNC_PING -> {
                                val pong = PortalTelemetryPacket(
                                    type = TelemetryType.SYNC_PONG,
                                    sessionId = parsed.sessionId,
                                    timestampMs = System.currentTimeMillis(),
                                    edgeSide = parsed.edgeSide,
                                    sampleIndex = parsed.sampleIndex,
                                    t1 = parsed.t1,
                                    t2 = t4,
                                    t3 = System.currentTimeMillis()
                                )
                                sendPacketNow(pong, senderIp)
                            }
                            TelemetryType.SYNC_PONG -> {
                                clockEstimator.recordSample(senderIp, parsed.t1, parsed.t2, parsed.t3, t4)
                            }
                            else -> {
                                _incomingEvents.tryEmit(parsed)
                            }
                        }
                    }
                } catch (e: Exception) {
                    if (isActive) {
                        Log.w(TAG, "Telemetry rx loop restart: ${e.message}")
                        delay(300L)
                    }
                }
            }
        }

        // 2. Conflated 120Hz (8ms) drag telemetry drainer
        scope.launch {
            var lastSentMs = 0L
            for ((pkt, targetIp) in dragConflatedChannel) {
                val now = System.currentTimeMillis()
                val elapsed = now - lastSentMs
                if (elapsed < 8L) {
                    delay(8L - elapsed)
                }
                sendPacketNow(pkt, targetIp)
                lastSentMs = System.currentTimeMillis()
            }
        }
    }

    fun runClockCalibration(peerIp: String, sessionId: String, edgeSide: String) {
        if (peerIp.isBlank() || peerIp == "127.0.0.1") return
        scope.launch {
            repeat(5) { idx ->
                val ping = PortalTelemetryPacket(
                    type = TelemetryType.SYNC_PING,
                    sessionId = sessionId,
                    timestampMs = System.currentTimeMillis(),
                    edgeSide = edgeSide,
                    sampleIndex = idx,
                    t1 = System.currentTimeMillis()
                )
                sendPacketNow(ping, peerIp)
                delay(35L)
            }
        }
    }

    fun hasConfirmedSync(peerIp: String?): Boolean = clockEstimator.hasConfirmedSync(peerIp)

    fun injectTcpFallbackPacket(packet: PortalTelemetryPacket) {
        _incomingEvents.tryEmit(packet)
    }

    fun offerDragUpdate(packet: PortalTelemetryPacket, targetIp: String?) {
        if (targetIp.isNullOrBlank()) return
        dragConflatedChannel.trySend(packet to targetIp)
    }

    fun sendImmediate(packet: PortalTelemetryPacket, targetIp: String?, redundantBurst: Boolean = false) {
        if (targetIp.isNullOrBlank()) return
        scope.launch {
            sendPacketNow(packet, targetIp)
            if (redundantBurst) {
                delay(20L)
                sendPacketNow(packet, targetIp)
            }
        }
    }

    private fun sendPacketNow(packet: PortalTelemetryPacket, targetIp: String) {
        try {
            val bytes = packet.toCompactJson().toByteArray(Charsets.UTF_8)
            val sock = txSocket ?: DatagramSocket().apply {
                sendBufferSize = 262144
                broadcast = true
            }.also { txSocket = it }
            val dgram = DatagramPacket(bytes, bytes.size, InetAddress.getByName(targetIp), TELEMETRY_PORT)
            sock.send(dgram)
        } catch (_: Exception) {
        }
    }

    fun stop() {
        try { rxSocket?.close() } catch (_: Exception) {}
        try { txSocket?.close() } catch (_: Exception) {}
        isStarted = false
    }
}
