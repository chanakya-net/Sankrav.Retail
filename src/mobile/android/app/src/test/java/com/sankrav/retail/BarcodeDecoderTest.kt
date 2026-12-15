package com.sankrav.retail

import com.google.zxing.BarcodeFormat
import com.google.zxing.MultiFormatWriter
import com.sankrav.retail.features.products.BarcodeDecoder
import com.sankrav.retail.features.products.scannedBarcode
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test
import java.nio.ByteBuffer

internal class BarcodeDecoderTest {
    private fun setup() = BarcodeDecoder()

    @Test
    fun readsPaddedAndRotatedSensorFramesWithoutDroppingZeros() {
        val decoder = setup()
        val cases =
            mapOf(
                BarcodeFormat.CODE_128 to "0012345678905",
                BarcodeFormat.EAN_13 to "8901030865923",
                BarcodeFormat.EAN_8 to "12345670",
                BarcodeFormat.QR_CODE to "00-WHITE-BOX",
                BarcodeFormat.UPC_A to "036000291452",
                BarcodeFormat.CODE_39 to "SKU-0001",
            )
        for ((format, code) in cases) {
            verifyFrames(decoder, format, code)
        }
    }

    private fun verifyFrames(
        decoder: BarcodeDecoder,
        format: BarcodeFormat,
        code: String,
        expected: String = code,
    ) {
        val image = MultiFormatWriter().encode(code, format, 500, 250)
        val width = image.width
        val height = image.height
        val stride = width + 16
        val normal = ByteBuffer.allocate(stride * height)
        val rotated = ByteBuffer.allocate(height * width)
        for (y in 0 until height) {
            for (x in 0 until width) {
                val color = if (image[x, y]) 0.toByte() else (-1).toByte()
                normal.put(y * stride + x, color)
                rotated.put((width - x - 1) * height + y, color)
            }
        }
        val read = decoder.decode(normal, width, height, stride, false)
        assertEquals(expected, read)
        assertEquals(read, decoder.decode(rotated, height, width, height, true))
    }

    @Test
    fun upcAAndItsZeroPrefixedEanEncodingAgreeWithoutChangingCode128() {
        val decoder = setup()
        verifyFrames(decoder, BarcodeFormat.UPC_A, "036000291452")
        verifyFrames(decoder, BarcodeFormat.EAN_13, "0036000291452", expected = "036000291452")
        verifyFrames(decoder, BarcodeFormat.CODE_128, "0036000291452")
    }

    @Test
    fun invalidOrIncompleteFramesAndCodesDoNotBecomeInput() {
        val decoder = setup()
        assertNull(decoder.decode(ByteBuffer.allocate(5), 200, 100, 216, false))
        assertNull(decoder.decode(ByteBuffer.allocate(20000), 200, 100, 200, false))
        assertEquals("0001", " 0001 ".scannedBarcode())
        assertNull("00\n11".scannedBarcode())
        assertNull("x".repeat(129).scannedBarcode())
        assertNull("   ".scannedBarcode())
    }
}
