package com.sankrav.retail

import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Shop
import com.sankrav.retail.features.offline.InvoiceUnits
import com.sankrav.retail.features.offline.ReservationScope
import com.sankrav.retail.features.offline.offlineRestriction
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.math.BigDecimal

internal class OfflineFoundationTest {
    private val permit = contract("licensing/offline-permit-v1.json")
    private val grant =
        permit
            .getValue("grant")
            .jsonObject
            .getValue("fields")
            .jsonObject
    private val scope = ReservationScope(grant.field("userId"), grant.field("shopId"), grant.field("sessionId"))

    private fun setup(role: String) = Account(scope.userId, scope.sessionId, scope.shopId, listOf(Shop(scope.shopId, "Example", role)), 1)

    @Test
    fun offlinePrecheckCannotAuthorizeOrTransferReservations() {
        for (role in listOf("Owner", "Manager")) {
            val account = setup(role)
            assertEquals(R.string.offline_not_ready, offlineRestriction(account))
            assertEquals(R.string.offline_not_ready, offlineRestriction(account, scope))
            assertEquals(R.string.offline_session, offlineRestriction(account, scope.copy(userId = OTHER_ID)))
            assertEquals(R.string.offline_session, offlineRestriction(account, scope.copy(sessionId = OTHER_ID)))
            assertEquals(R.string.offline_session, offlineRestriction(account, scope.copy(shopId = OTHER_ID)))
            assertEquals(R.string.offline_session, offlineRestriction(account.copy(sessionId = null), scope))
            assertEquals(R.string.offline_session, offlineRestriction(account.copy(sessionId = OTHER_ID), scope))
        }
        for (role in listOf("Staff", "Unknown")) {
            assertEquals(R.string.offline_role, offlineRestriction(setup(role), scope))
        }
    }

    @Test
    fun grantPermitAndDeliveryRetainWireIdentifiersAndSignedBytes() {
        val signed = permit.getValue("permit").jsonObject
        assertEquals(InvoiceUnits.GRANT_TYPE, permit.getValue("grant").jsonObject.field("type"))
        assertEquals(InvoiceUnits.PERMIT_TYPE, signed.field("type"))
        val delivery = contract("licensing/offline-permit-delivery-v1.json")
        val evidence =
            delivery
                .getValue("issuedRecord")
                .jsonObject
                .getValue("licencePermit")
                .jsonObject
        assertEquals(grant.field("grantId"), evidence.field("grantId"))
        assertTrue(signed.field("token").toByteArray().contentEquals(evidence.field("signedPermit").toByteArray()))
    }

    @Test
    fun allContractInvoiceInputsPreserveDecimalScaleAcrossTheWireBoundary() {
        val fixtures =
            mapOf(
                "offline-invoice-arithmetic-v1.json" to 16,
                "offline-invoice-arithmetic-v1-corpus.json" to 80,
                "offline-invoice-document-v3.json" to 27,
            )
        var lines = 0
        for ((path, count) in fixtures) {
            val cases = contract(path).getValue("cases").jsonArray
            assertEquals(path, count, cases.size)
            assertEquals(count, cases.map { it.jsonObject.field("name") }.toSet().size)
            cases.forEach {
                val input = it.jsonObject["input"]?.jsonObject ?: it.jsonObject
                input.getValue("lines").jsonArray.forEach { item ->
                    checkUnits(item.jsonObject)
                    lines++
                }
            }
        }
        assertEquals(331, lines)
    }

    private fun checkUnits(item: JsonObject) {
        val price = if ("salesPrice" in item) "salesPrice" else "unitPrice"
        for ((key, scale) in mapOf(price to 2, "quantity" to 3, "taxRatePercent" to 2)) {
            val source = item.field(key)
            val exact = checkNotNull(InvoiceUnits.exact(source, scale)) { "Invalid contract field $key" }
            val wire = InvoiceUnits.wire(exact, scale)
            assertEquals(0, BigDecimal(source).compareTo(BigDecimal(wire)))
        }
    }

    @Test
    fun maximumScaleIsAnUpperBoundAndWholeUnitsCannotRoundUpSilently() {
        val quantities = contract("quantity-units-v1.json")
        val maximum = quantities.field("maxScale").toInt()
        assertEquals(3, maximum)
        val units = quantities.getValue("units").jsonArray
        assertEquals(14, units.size)
        for (unit in units) {
            val scale = unit.jsonObject.field("scale").toInt()
            assertTrue(scale in 0..maximum)
            assertEquals(if (scale == 0) null else 1_333L, InvoiceUnits.exact("1.333", scale))
        }
        assertNull(InvoiceUnits.exact("123.4567", maximum))
        assertNull(InvoiceUnits.exact("1E30000", 2))
        assertNull(InvoiceUnits.exact("1.1", Int.MAX_VALUE))
        assertEquals(Long.MIN_VALUE, InvoiceUnits.exact("-92233720368547758.08", 2))
        assertEquals(Long.MAX_VALUE, InvoiceUnits.exact("92233720368547758.07", 2))
    }
}
