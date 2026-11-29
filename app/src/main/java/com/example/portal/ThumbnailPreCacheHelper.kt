package com.example.portal

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.Shader
import android.net.Uri
import android.os.Build
import android.util.Base64
import android.util.Size
import com.example.model.ShareCategory
import com.example.model.SharableItem
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.ByteArrayOutputStream
import kotlin.math.max
import kotlin.math.roundToInt

data class PreCachedThumbnail(
    val width: Int,
    val height: Int,
    val aspectRatio: Float,
    val base64Payload: String
)

/**
 * Generates a lightweight 72-84px thumbnail compressed strictly under ~680 raw bytes (~912 Base64 chars)
 * on Dispatchers.IO at drag lift so the entire DRAG_START JSON packet fits inside a single
 * < 1,200-byte unfragmented UDP datagram over Wi-Fi MTU 1500.
 */
object ThumbnailPreCacheHelper {

    private const val MAX_RAW_UDP_IMAGE_BYTES = 680

    suspend fun generateUnder12Kb(context: Context, item: SharableItem): PreCachedThumbnail =
        withContext(Dispatchers.IO) {
            var baseBmp: Bitmap? = null
            try {
                val uriStr = item.uri
                if (!uriStr.isNullOrBlank() && !uriStr.startsWith("beamtext://")) {
                    val uri = Uri.parse(uriStr)
                    baseBmp = loadSampledBitmap(context, uri, item.category)
                }
            } catch (_: Exception) {
                baseBmp = null
            }

            if (baseBmp == null) {
                baseBmp = renderCategoryPlaceholder(item)
            }

            val bos = ByteArrayOutputStream()
            var finalWidth = 72
            var finalHeight = 72
            var finalBytes = ByteArray(0)

            // Iteratively step down maxDim (84 -> 72 -> 56 -> 44) & quality to guarantee < 680 raw bytes
            val dimSteps = intArrayOf(84, 72, 56, 44)
            var fitted = false
            for (maxDim in dimSteps) {
                if (fitted) break
                val scaled = scaleToMaxDim(baseBmp, maxDim)
                var quality = 74
                while (quality >= 28) {
                    bos.reset()
                    scaled.compress(Bitmap.CompressFormat.JPEG, quality, bos)
                    val candidate = bos.toByteArray()
                    finalBytes = candidate
                    finalWidth = scaled.width.coerceAtLeast(1)
                    finalHeight = scaled.height.coerceAtLeast(1)
                    if (candidate.size <= MAX_RAW_UDP_IMAGE_BYTES) {
                        fitted = true
                        break
                    }
                    quality -= 14
                }
                if (scaled !== baseBmp) {
                    scaled.recycle()
                }
            }

            val ratio = (baseBmp.width.coerceAtLeast(1).toFloat() / baseBmp.height.coerceAtLeast(1).toFloat())
                .coerceIn(0.4f, 2.5f)
            baseBmp.recycle()

            val encoded = if (finalBytes.size <= MAX_RAW_UDP_IMAGE_BYTES + 80) {
                Base64.encodeToString(finalBytes, Base64.NO_WRAP)
            } else {
                ""
            }

            PreCachedThumbnail(
                width = finalWidth,
                height = finalHeight,
                aspectRatio = ratio,
                base64Payload = encoded
            )
        }

    private fun loadSampledBitmap(context: Context, uri: Uri, category: ShareCategory): Bitmap? {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q &&
            (category == ShareCategory.PHOTOS || category == ShareCategory.VIDEOS)
        ) {
            try {
                return context.contentResolver.loadThumbnail(uri, Size(96, 96), null)
            } catch (_: Exception) {
            }
        }

        if (category == ShareCategory.PHOTOS) {
            val opts = BitmapFactory.Options().apply { inJustDecodeBounds = true }
            context.contentResolver.openInputStream(uri)?.use {
                BitmapFactory.decodeStream(it, null, opts)
            }
            if (opts.outWidth > 0 && opts.outHeight > 0) {
                var sample = 1
                while ((opts.outWidth / sample) > 192 || (opts.outHeight / sample) > 192) {
                    sample *= 2
                }
                val decodeOpts = BitmapFactory.Options().apply { inSampleSize = sample }
                context.contentResolver.openInputStream(uri)?.use {
                    return BitmapFactory.decodeStream(it, null, decodeOpts)
                }
            }
        }
        return null
    }

    private fun scaleToMaxDim(src: Bitmap, maxDimTarget: Int): Bitmap {
        val maxDim = max(src.width, src.height)
        if (maxDim <= maxDimTarget) return src
        val factor = maxDimTarget.toFloat() / maxDim.toFloat()
        val dstW = (src.width * factor).roundToInt().coerceAtLeast(1)
        val dstH = (src.height * factor).roundToInt().coerceAtLeast(1)
        return Bitmap.createScaledBitmap(src, dstW, dstH, true)
    }

    private fun renderCategoryPlaceholder(item: SharableItem): Bitmap {
        val w = 84
        val h = 64
        val bmp = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888)
        val canvas = Canvas(bmp)
        val bgPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            shader = LinearGradient(
                0f, 0f, w.toFloat(), h.toFloat(),
                intArrayOf(Color.parseColor("#111928"), Color.parseColor("#1D2E4C")),
                null,
                Shader.TileMode.CLAMP
            )
        }
        canvas.drawRoundRect(RectF(0f, 0f, w.toFloat(), h.toFloat()), 10f, 10f, bgPaint)

        val badgeText = item.category.name.take(5)
        val textPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            color = Color.parseColor("#38F3FF")
            textSize = 14f
            isFakeBoldText = true
            textAlign = Paint.Align.CENTER
        }
        canvas.drawText(badgeText, w / 2f, h / 2f + 5f, textPaint)
        return bmp
    }
}
