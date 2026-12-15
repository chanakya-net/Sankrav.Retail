package com.sankrav.retail

import com.sankrav.retail.R
import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.features.products.ProductClient
import com.sankrav.retail.features.products.ProductDraft
import com.sankrav.retail.features.products.ProductEdit
import com.sankrav.retail.features.products.ProductsState
import com.sankrav.retail.features.products.SalesMode
import com.sankrav.retail.features.products.Supply
import com.sankrav.retail.features.products.productScales
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.IOException

internal class ProductTest {
    private val productDraft = ProductDraft(name = " Rice ", barcode = " 001 ", unit = "kg", hsn = "1006", rate = "2.50")
    private val created =
        """
        {"id":"a","name":"Rice","barcode":"001","uom":"kg","isActive":true,
        "currentStock":0,"stockStatus":"critical"}
        """.trimIndent()

    private fun setup(block: suspend MerchantHarness.(ProductClient) -> Unit) =
        runBlocking {
            MerchantHarness().use { it.block(ProductClient(it.api, it.sessions, it.secrets)) }
        }

    @Test
    fun readsInactiveItemsAndAllPages() =
        setup { client ->
            val account = owner("Manager")
            val row = created.replace("true", "false").replace("critical", "inactive")
            enqueue("""{"items":[$row],"pageSize":20,"pageNumber":2,"totalCount":41}""")
            val result = client.browse(account, ProductsState(page = 2, search = " Rice "))
            expect("GET", "items?search=Rice&status=all&pageNumber=2&pageSize=20")
            assertFalse(result.rows.single().isActive)
            assertTrue(result.hasNext)
        }

    @Test
    fun verifiedProductClearsPendingAndKeepsDecimals() =
        setup { client ->
            val account = owner()
            enqueue("""{"shopId":"$SHOP_ID","salesGstMode":"Regular"}""")
            val mode = client.mode(account)
            expect("GET", "shops/$SHOP_ID")
            enqueue("""{"barcode":"001"}""")
            assertEquals("001", client.generate(account))
            expect("POST", "items/barcodes/generate")
            enqueue(created)
            client.create(account, ProductEdit(productDraft, "first"), mode)
            val body = expect("POST", "items").json()
            assertEquals("001", body.field("barcode"))
            assertEquals("Rice", body.field("name"))
            assertEquals("3", body.field("quantityScale"))
            assertEquals("2.50", body.field("defaultTaxRatePercent"))
            assertFalse(body.getValue("defaultTaxRatePercent").jsonPrimitive.isString)
            assertNull(client.restore(account).edit)
        }

    @Test
    fun lostReplyCannotBeResentOrOverwrittenByAutosave() =
        setup { client ->
            val account = owner()
            val submitted = ProductEdit(productDraft, "first")
            drop()
            expectFailure<IOException> { client.create(account, submitted, SalesMode.Regular) }
            expect("POST", "items")
            expectFailure<StorageFailure> { client.write(account, ProductEdit(productDraft)) }
            expectFailure<StorageFailure> { client.create(account, submitted, SalesMode.Regular) }
            assertEquals(1, server.requestCount)
            assertEquals("001", client.restore(account).search)
            assertNull(client.restore(account.copy(userId = OTHER_ID)).edit)
            assertNull(client.restore(account.copy(shops = account.shops.map { it.copy(role = "Staff") })).edit)
            client.write(account, ProductEdit(productDraft), "first")
            assertTrue(client.restore(account).adding)
        }

    @Test
    fun duplicateKeepsDraftEditable() =
        setup { client ->
            val account = owner()
            fail("Item.BarcodeAlreadyExists", 409)
            expectFailure<ApiFailure> { client.create(account, ProductEdit(productDraft, "first"), SalesMode.Regular) }
            assertEquals(ProductEdit(productDraft), client.restore(account).edit)
        }

    @Test
    fun validatesSupplyAndAllUnitAliases() {
        contract("quantity-units-v1.json").getValue("units").jsonArray.forEach { unit ->
            unit.jsonObject.getValue("aliases").jsonArray.forEach {
                assertEquals(unit.jsonObject.field("scale").toInt(), productScales[it.jsonPrimitive.content])
            }
        }
        assertEquals(R.string.product_hsn_required, productDraft.copy(hsn = "").validate(SalesMode.Regular))
        assertEquals(R.string.product_rate_invalid, productDraft.copy(rate = "0").validate(SalesMode.Regular))
        assertEquals(R.string.product_hsn_invalid, productDraft.copy(hsn = "12345").validate(SalesMode.Regular))
        assertEquals("0", productDraft.copy(supply = Supply.Exempt).payload(SalesMode.Regular).field("defaultTaxRatePercent"))
        assertEquals("0", productDraft.payload(SalesMode.NoGst).field("defaultTaxRatePercent"))
        assertEquals("null", productDraft.payload(SalesMode.NoGst).field("hsnCode"))
        assertNull(productDraft.copy(supply = Supply.NonGst, hsn = "").validate(SalesMode.Regular))
    }
}
