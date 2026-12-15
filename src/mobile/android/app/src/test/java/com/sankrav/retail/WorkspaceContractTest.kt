package com.sankrav.retail

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.merchantJson
import com.sankrav.retail.features.dashboard.DashboardOverviewDto
import com.sankrav.retail.features.dashboard.availableMenuGroups
import com.sankrav.retail.features.parties.CustomerDraft
import com.sankrav.retail.features.parties.CustomerDto
import com.sankrav.retail.features.parties.CustomerRegType
import com.sankrav.retail.features.parties.DirectoryPage
import com.sankrav.retail.features.parties.SupplierDraft
import com.sankrav.retail.features.parties.SupplierDto
import com.sankrav.retail.features.parties.SupplierRegType
import com.sankrav.retail.features.parties.buildAddCustomerJson
import com.sankrav.retail.features.parties.manual
import com.sankrav.retail.features.parties.validateCustomerDraft
import com.sankrav.retail.features.parties.validateSupplierDraft
import com.sankrav.retail.features.parties.withTaxNumber
import com.sankrav.retail.features.parties.withType
import com.sankrav.retail.features.subscription.SubscriptionClient
import com.sankrav.retail.features.subscription.SubscriptionLoadResult
import com.sankrav.retail.features.subscription.isCurrentAuthority
import com.sankrav.retail.features.subscription.mapAuthorityError
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.SerializationException
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.math.BigDecimal
import java.time.Instant

internal class WorkspaceContractTest {
    private val data = contract("workspace-v1.json")
    private val gst = "27AAPFU0939F1ZV"

    @Test
    fun everyAvailableMenuDestinationMatchesTheRoleContract() {
        val expected = merchantJson.decodeFromString<Map<String, List<String>>>(data.getValue("destinations").toString())
        val keys =
            mapOf(
                R.string.nav_products to "nav_products",
                R.string.nav_customers to "nav_customers",
                R.string.nav_suppliers to "nav_suppliers",
                R.string.nav_subscription to "nav_subscription",
            )
        for ((role, allowed) in expected) {
            val items = availableMenuGroups(role).flatMap { it.items }
            assertEquals(allowed, items.map { keys.getValue(it.label) })
        }
    }

    @Test
    fun pagedBalancesKeepEveryPaiseAndMalformedMetricsAreRejected() {
        val customers = merchantJson.decodeFromString<DirectoryPage<CustomerDto>>(data.getValue("customers").toString())
        val suppliers = merchantJson.decodeFromString<DirectoryPage<SupplierDto>>(data.getValue("suppliers").toString())
        assertEquals(BigDecimal("90071992547409.93"), customers.items.single().outstandingDue)
        assertEquals(BigDecimal("-0.01"), suppliers.items.single().balanceDue)
        val valid = contract("dashboard-v1.json").toString()
        val malformed = valid.replace("34600.18", "\"malformed\"")
        for (payload in listOf("{}", malformed)) {
            org.junit.Assert.assertThrows(SerializationException::class.java) {
                org.junit.Assert.assertNotNull(merchantJson.decodeFromString<DashboardOverviewDto>(payload))
            }
        }
    }

    @Test
    fun manualEntryRetainsTheNumberAndEditsInvalidateTheLookup() {
        val customer = CustomerDraft(registeredChoice = true, lookupGstin = gst, name = "Test", phoneNumber = "1234567").manual()
        assertEquals(gst, customer.gstin)
        assertEquals(R.string.gst_invalid, validateCustomerDraft(customer, isOwner = true, canManageCredit = true))
        val ready = customer.copy(registrationType = CustomerRegType.Regular, lookupId = OTHER_ID, creditTermsDays = "0")
        assertNull(validateCustomerDraft(ready, isOwner = true, canManageCredit = true))
        assertEquals(OTHER_ID, buildAddCustomerJson(ready, isOwner = true, canManageCredit = true).field("gstLookupId"))
        assertNull(ready.withTaxNumber("29").lookupId)
        val manual =
            SupplierDraft(
                registeredChoice = true,
                lookupGstin = gst,
                name = "Supplier",
                address = "Road",
                city = "Mumbai",
                pin = "400001",
            ).manual()
        assertEquals("AAPFU0939F", manual.pan)
        assertEquals(SupplierRegType.Choose, manual.registrationType)
        assertNull(validateSupplierDraft(manual.withType(SupplierRegType.Regular)))
        val edited = manual.copy(lookupId = OTHER_ID).withTaxNumber("29")
        assertEquals("", edited.pan)
        assertEquals("29", edited.stateCode)
        assertNull(edited.lookupId)
        assertNull(manual.copy(lookupId = OTHER_ID).withType(SupplierRegType.Overseas).lookupId)
    }

    @Test
    fun onlyBoundCurrentTradingEvidenceIsUsable() =
        runBlocking {
            MerchantHarness().use { test ->
                val owner = test.owner()
                val client = SubscriptionClient(test.api, test.sessions)
                val status = data.getValue("status").toString()
                val authority = data.getValue("authority").toString()
                test.enqueue(status)
                test.enqueue(authority)
                val valid = client.fetch(owner) as SubscriptionLoadResult.Loaded
                val evidence = checkNotNull(valid.authority)
                assertTrue(isCurrentAuthority(evidence, Instant.parse(evidence.authorityVerifiedAt)))
                assertFalse(isCurrentAuthority(evidence, Instant.parse(evidence.validUntil)))
                test.enqueue(status.replace(SHOP_ID, OTHER_ID))
                assertTrue(client.fetch(owner) is SubscriptionLoadResult.Failed)
                test.enqueue(status)
                test.enqueue(authority.replace(SHOP_ID, OTHER_ID))
                assertNull((client.fetch(owner) as SubscriptionLoadResult.Loaded).authority)
                test.enqueue(status)
                test.enqueue(data.getValue("denial").toString(), 403)
                val denial = client.fetch(owner) as SubscriptionLoadResult.Loaded
                assertEquals(false, denial.denialEnforced)
                assertEquals(R.string.sub_authority_expired, denial.authorityErrorRes)
                assertEquals(R.string.sub_authority_busy, mapAuthorityError(ApiFailure(409, "Licence.Busy")))
                assertEquals(R.string.sub_authority_pending, mapAuthorityError(ApiFailure(403, "Licence.PendingActivation")))
            }
        }
}
