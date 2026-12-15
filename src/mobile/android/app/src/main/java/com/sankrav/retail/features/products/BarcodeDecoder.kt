package com.sankrav.retail.features.products

import com.google.zxing.BarcodeFormat
import com.google.zxing.BinaryBitmap
import com.google.zxing.DecodeHintType
import com.google.zxing.MultiFormatReader
import com.google.zxing.NotFoundException
import com.google.zxing.PlanarYUVLuminanceSource
import com.google.zxing.common.HybridBinarizer
import java.nio.ByteBuffer

internal fun String.scannedBarcode(): String? = takeIf { length <= 128 && isNotBlank() && none(Char::isISOControl) }?.trim()

// CameraX delivers a padded Y plane in sensor orientation. One reader and buffer per analysis thread.
internal class BarcodeDecoder {
    private val formats =
        listOf(
            BarcodeFormat.CODE_128,
            BarcodeFormat.CODE_39,
            BarcodeFormat.EAN_13,
            BarcodeFormat.EAN_8,
            BarcodeFormat.UPC_A,
            BarcodeFormat.UPC_E,
            BarcodeFormat.QR_CODE,
        )
    private val reader = MultiFormatReader().apply { setHints(mapOf(DecodeHintType.POSSIBLE_FORMATS to formats)) }
    private var buffer = ByteArray(0)
    private var rotated = ByteArray(0)

    fun decode(
        plane: ByteBuffer,
        width: Int,
        height: Int,
        stride: Int,
        portrait: Boolean,
    ): String? {
        if (width <= 0 || height <= 0 || stride < width || plane.remaining() < stride * (height - 1) + width) return null
        val bytes = stride * height
        if (buffer.size < bytes) buffer = ByteArray(bytes)
        plane.get(buffer, 0, minOf(bytes, plane.remaining()))
        if (!portrait) read(buffer, width, height, stride)?.let { return it }
        if (rotated.size < width * height) rotated = ByteArray(width * height)
        for (y in 0 until height) {
            for (x in 0 until width) {
                rotated[x * height + height - y - 1] = buffer[y * stride + x]
            }
        }
        return read(rotated, height, width, height) ?: if (portrait) read(buffer, width, height, stride) else null
    }

    private fun read(
        data: ByteArray,
        width: Int,
        height: Int,
        stride: Int,
    ): String? {
        val source = PlanarYUVLuminanceSource(data, stride, height, 0, 0, width, height, false)
        return try {
            reader.decodeWithState(BinaryBitmap(HybridBinarizer(source))).text
        } catch (_: NotFoundException) {
            null
        } finally {
            reader.reset()
        }
    }
}
