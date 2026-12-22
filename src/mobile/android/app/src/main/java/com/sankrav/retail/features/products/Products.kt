package com.sankrav.retail.features.products

import com.sankrav.retail.R
import com.sankrav.retail.core.MoneyDecimal
import com.sankrav.retail.core.ui.Problem
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import java.math.BigDecimal

@Serializable
internal data class Product(
    val id: String,
    val name: String,
    val barcode: String,
    val uom: String,
    val currentStock: MoneyDecimal,
    val unitPrice: MoneyDecimal? = null,
    val stockStatus: String,
    val isActive: Boolean,
    val description: String? = null,
    val hsnCode: String? = null,
)

internal enum class Supply(
    val label: Int,
) {
    Taxable(R.string.supply_taxable),
    NilRated(R.string.supply_nilrated),
    Exempt(R.string.supply_exempt),
    NonGst(R.string.supply_nongst),
}

internal enum class ProductFilter(
    val label: Int,
) {
    All(R.string.product_all),
    Active(R.string.common_active),
    Inactive(R.string.common_inactive),
    RunningLow(R.string.product_low_stock),
    Critical(R.string.product_out_of_stock),
    InStock(R.string.product_in_stock),
}

internal enum class SalesMode { NoGst, Composition, Regular, Undeclared }

@Serializable
internal data class ProductDraft(
    val name: String = "",
    val barcode: String = "",
    val description: String = "",
    val unit: String = "PCS",
    val precision: Int = 0,
    val active: Boolean = true,
    val hsn: String = "",
    val supply: Supply = Supply.Taxable,
    val rate: String = "0",
) {
    val normalizedUnit get() = unit.trim().uppercase()
    val fixedScale get() = productScales[normalizedUnit]

    fun validate(mode: SalesMode): Int? =
        when {
            name.isBlank() -> R.string.product_name_required
            barcode.isBlank() -> R.string.product_barcode_required
            unit.isBlank() -> R.string.product_unit_required
            name.trim().length > 180 || barcode.trim().length > 128 || unit.trim().length > 32 -> R.string.validation_failed
            description.trim().length > 1000 || precision !in 0..3 -> R.string.validation_failed
            mode == SalesMode.NoGst -> null
            hsn.isNotBlank() && !hsn.trim().matches(Regex("[0-9]{4}([0-9]{2}){0,2}")) -> R.string.product_hsn_invalid
            mode == SalesMode.Regular && supply != Supply.NonGst && hsn.isBlank() -> R.string.product_hsn_required
            supply == Supply.Taxable && !validRate(mode) -> R.string.product_rate_invalid
            else -> null
        }

    private fun validRate(mode: SalesMode): Boolean {
        if (!rate.trim().matches(Regex("[0-9]{1,3}([.][0-9]{1,2})?"))) return false
        val value = rate.trim().toBigDecimal()
        return value <= BigDecimal(100) && (mode != SalesMode.Regular || value.signum() > 0)
    }

    fun payload(mode: SalesMode) =
        buildJsonObject {
            val gst = mode != SalesMode.NoGst
            put("name", name.trim())
            put("barcode", barcode.trim())
            put("description", description.trim().ifEmpty { null })
            put("uom", unit.trim())
            put("quantityScale", fixedScale ?: precision)
            put("isActive", active)
            put("hsnCode", hsn.trim().takeIf { gst && it.isNotEmpty() })
            put("supplyClass", if (gst) supply.name else Supply.Taxable.name)
            put("defaultTaxRatePercent", if (gst && supply == Supply.Taxable) rate.trim().toBigDecimal() else BigDecimal.ZERO)
        }
}

@Serializable
internal data class ProductEdit(
    val draft: ProductDraft,
    val transaction: String? = null,
)

internal data class ProductsState(
    val search: String = "",
    val filter: ProductFilter = ProductFilter.All,
    val page: Int = 1,
    val rows: List<Product> = emptyList(),
    val total: Int? = null,
    val hasNext: Boolean = false,
    val edit: ProductEdit? = null,
    val mode: SalesMode? = null,
    val loading: Boolean = false,
    val saving: Boolean = false,
    val error: Problem? = null,
    val saved: String? = null,
    val barcodeRevision: Int = 0,
    val replacementBarcode: String? = null,
    val cooling: Boolean = false,
) {
    fun offerBarcode(code: String): ProductsState {
        val original = edit?.draft ?: return this
        if (original.barcode.isNotBlank() && original.barcode != code) return copy(replacementBarcode = code)
        return withBarcode(code)
    }

    fun withBarcode(code: String): ProductsState {
        val original = edit?.draft ?: return this
        return copy(
            edit = ProductEdit(original.copy(barcode = code)),
            barcodeRevision = barcodeRevision + 1,
            replacementBarcode = null,
            error = null,
        )
    }

    val canRefresh get() = !loading && !saving && !cooling
    val pending get() = edit?.transaction != null
    val adding get() = edit != null && !pending
}

internal sealed interface ProductAction {
    data object Refresh : ProductAction

    data class Search(
        val text: String,
    ) : ProductAction

    data class Filter(
        val value: ProductFilter,
    ) : ProductAction

    data class Page(
        val number: Int,
    ) : ProductAction

    data object Add : ProductAction

    data class Edit(
        val change: (ProductDraft) -> ProductDraft,
    ) : ProductAction

    data class Scan(
        val barcode: String,
    ) : ProductAction

    data object Generate : ProductAction

    data object ReplaceBarcode : ProductAction

    data object KeepBarcode : ProductAction

    data object Save : ProductAction

    data object Cancel : ProductAction

    data object Found : ProductAction

    data object Review : ProductAction
}

// src/backend/tests/contracts/quantity-units-v1.json defines the fixed scales, including aliases.
internal val productScales =
    buildMap {
        "PCS PC PIECE PIECES NOS NO NUMBER NUMBERS UNIT UNITS EA EACH".split(" ").forEach { put(it, 0) }
        "PKT PACK PACKS PACKET PACKETS PAC".split(" ").forEach { put(it, 0) }
        "BOX BOXES".split(" ").forEach { put(it, 0) }
        "DOZ DOZEN DOZENS".split(" ").forEach { put(it, 0) }
        "PAIR PAIRS PRS".split(" ").forEach { put(it, 0) }
        "SET SETS".split(" ").forEach { put(it, 0) }
        "BTL BOTTLE BOTTLES".split(" ").forEach { put(it, 0) }
        "BAG BAGS".split(" ").forEach { put(it, 0) }
        "KG KGS KILO KILOS KILOGRAM KILOGRAMS".split(" ").forEach { put(it, 3) }
        "G GM GMS GRAM GRAMS".split(" ").forEach { put(it, 0) }
        "L LTR LTRS LITRE LITRES LITER LITERS".split(" ").forEach { put(it, 3) }
        "ML MLT MILLILITRE MILLILITRES MILLILITER MILLILITERS".split(" ").forEach { put(it, 0) }
        "M MTR MTRS METRE METRES METER METERS".split(" ").forEach { put(it, 3) }
        "CM CMS CENTIMETRE CENTIMETRES CENTIMETER CENTIMETERS".split(" ").forEach { put(it, 0) }
    }
