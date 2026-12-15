package com.sankrav.retail

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.FontScale
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.getUnclippedBoundsInRoot
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextInputSelection
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeDown
import androidx.compose.ui.test.then
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.test.platform.app.InstrumentationRegistry
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.products.Product
import com.sankrav.retail.features.products.ProductAction
import com.sankrav.retail.features.products.ProductDraft
import com.sankrav.retail.features.products.ProductEdit
import com.sankrav.retail.features.products.ProductFilter
import com.sankrav.retail.features.products.ProductsScreen
import com.sankrav.retail.features.products.ProductsState
import com.sankrav.retail.features.products.SalesMode
import com.sankrav.retail.features.products.ScanIssue
import com.sankrav.retail.theme.RetailTheme
import org.junit.Rule
import org.junit.Test
import java.text.NumberFormat
import java.util.Locale

internal class ProductTransitionTest {
    @get:Rule
    val compose = createComposeRule()
    private var wide by mutableStateOf(false)
    private var state by mutableStateOf(ProductsState(total = 0))
    private var saves = 0
    private var refreshes = 0

    private fun setup(textScale: Float = 1f) {
        compose.setContent {
            val size = if (wide) DpSize(900.dp, 820.dp) else DpSize(340.dp, 780.dp)
            val configuration = DeviceConfigurationOverride.ForcedSize(size) then DeviceConfigurationOverride.FontScale(textScale)
            DeviceConfigurationOverride(configuration) {
                RetailTheme { ProductsScreen(state, wide, ::dispatch) }
            }
        }
    }

    private fun dispatch(action: ProductAction) {
        when (action) {
            is ProductAction.Search -> {
                state = state.copy(search = action.text)
            }

            is ProductAction.Filter -> {
                state = state.copy(filter = action.value)
            }

            ProductAction.Refresh -> {
                refreshes++
                state = state.copy(loading = true)
            }

            ProductAction.Add -> {
                state = ProductsState(edit = ProductEdit(ProductDraft()), mode = SalesMode.Regular)
            }

            is ProductAction.Edit -> {
                state = state.copy(edit = ProductEdit(action.change(checkNotNull(state.edit).draft)))
            }

            ProductAction.Generate -> {
                state = state.offerBarcode("IB-000007")
            }

            ProductAction.ReplaceBarcode -> {
                state = state.withBarcode(checkNotNull(state.replacementBarcode))
            }

            ProductAction.KeepBarcode -> {
                state = state.copy(replacementBarcode = null)
            }

            ProductAction.Save -> {
                saves++
                state = state.copy(saving = true)
            }

            else -> {
                error("Unexpected action during resize")
            }
        }
    }

    @Test
    fun pullRefreshesOnceAndBothActionsStayBelowTheList() {
        setup()
        val grid = compose.onNodeWithTag("catalogue")
        grid.performTouchInput { swipeDown() }
        compose.waitForIdle()
        grid.performTouchInput { swipeDown() }
        compose.runOnIdle { check(refreshes == 1) }
        for (expanded in listOf(false, true)) {
            compose.runOnIdle { wide = expanded }
            val bottom = grid.fetchSemanticsNode().boundsInRoot.bottom
            val scan =
                compose
                    .onNodeWithTag("product-scan")
                    .assertIsDisplayed()
                    .fetchSemanticsNode()
                    .boundsInRoot
            val add =
                compose
                    .onNodeWithTag("add-product")
                    .assertIsDisplayed()
                    .fetchSemanticsNode()
                    .boundsInRoot
            check(scan.top >= bottom && add.top >= bottom && scan.right < add.left)
        }
    }

    @Test
    fun filterRemainsVisibleWhenSearchingAndChangingWindowSize() {
        val app = InstrumentationRegistry.getInstrumentation().targetContext
        setup()
        val search = compose.onNodeWithTag("product-search")
        val filter = compose.onNodeWithTag("product-filter")
        search.performTextInput("Tea")
        for (option in listOf(ProductFilter.Critical, ProductFilter.RunningLow, ProductFilter.All)) {
            filter.assertIsDisplayed().performClick()
            val name = app.getString(option.label)
            compose.onNodeWithText(name).performScrollTo().performClick()
            compose.runOnIdle { wide = !wide }
            filter.assertTextEquals(name)
            search.assertTextEquals("Tea")
            compose.runOnIdle { check(state.filter == option) }
        }
    }

    @Test
    fun largeTextKeepsTheBarcodeOnOneLineAndThePriceBelowTheName() {
        val item = Product("item", "Assam Leaf Tea 250 g", "8900000000001", "PCS", 18.toBigDecimal(), 145.toBigDecimal(), "inStock", true)
        state = ProductsState(rows = listOf(item), total = 1)
        setup(textScale = 2f)
        val name = compose.onNodeWithText(item.name, useUnmergedTree = true).getUnclippedBoundsInRoot()
        val barcode = compose.onNodeWithText(item.barcode, useUnmergedTree = true).getUnclippedBoundsInRoot()
        val app = InstrumentationRegistry.getInstrumentation().targetContext
        val price = NumberFormat.getCurrencyInstance(Locale.forLanguageTag("en-IN")).format(item.unitPrice)
        val caption = app.getString(R.string.product_unit_price)
        val amount = compose.onNodeWithText("$caption, $price", useUnmergedTree = true).getUnclippedBoundsInRoot()
        check(amount.top >= name.bottom && barcode.top >= amount.bottom)
        check(amount.bottom - amount.top <= 56.dp && barcode.bottom - barcode.top <= 48.dp)
    }

    @Test
    fun preservesSearchCursorDraftAndInFlightSave() {
        setup()
        val search = compose.onNodeWithTag("product-search")
        search.performTextInput("tea")
        compose.runOnIdle { wide = true }
        search.assertTextEquals("tea")
        compose.runOnIdle { wide = false }
        search.assertTextEquals("tea")
        compose.onNodeWithTag("add-product").performClick()
        val field = compose.onNodeWithTag("product-name")
        field.performScrollTo().performTextInput("sample")
        field.performTextInputSelection(TextRange(2))
        compose.runOnIdle { wide = true }
        field.performScrollTo().performTextInput("X")
        compose.runOnIdle { wide = false }
        field.performScrollTo().performTextInput("Y")
        field.assertTextEquals("saXYmple")
        compose.onNodeWithTag("product-save").performClick()
        for (expanded in listOf(true, false)) {
            compose.runOnIdle { wide = expanded }
            compose.onNodeWithTag("product-save").assertIsNotEnabled()
            compose.onNodeWithTag("product-back").assertIsNotEnabled()
            field.assertTextEquals("saXYmple")
        }
        compose.runOnIdle { check(saves == 1) }
    }

    @Test
    fun generateStaysVisibleAndReplacementSurvivesResizing() {
        setup()
        compose.onNodeWithTag("add-product").performClick()
        val field = compose.onNodeWithTag("product-barcode")
        val generate = compose.onNodeWithTag("product-generate")
        for (expanded in listOf(false, true, false)) {
            compose.runOnIdle { wide = expanded }
            generate.performScrollTo().assertIsDisplayed()
            val barcode = field.getUnclippedBoundsInRoot()
            val generator = generate.getUnclippedBoundsInRoot()
            val scanner = compose.onNodeWithTag("product-scan").assertIsDisplayed().getUnclippedBoundsInRoot()
            check(listOf(scanner, generator).all { it.right - it.left >= 48.dp && it.bottom - it.top >= 48.dp })
            check(scanner.top >= barcode.bottom && generator.top == scanner.top)
            check(generator.left - scanner.right >= 12.dp)
        }
        field.performTextInput("001")
        generate.performScrollTo().performClick()
        compose.runOnIdle { wide = true }
        compose.onNodeWithText("Current barcode").assertIsDisplayed()
        compose.onNodeWithText("New barcode").assertIsDisplayed()
        compose.onNodeWithTag("keep-barcode").performClick()
        field.assertTextEquals("001")
        generate.performScrollTo().performClick()
        compose.runOnIdle { wide = false }
        compose.onNodeWithTag("replace-barcode").performClick()
        field.assertTextEquals("IB-000007")
        compose.runOnIdle { check(saves == 0) }
    }

    @Test
    fun scannerRecoveryActionsDistinguishPermissionAndInvalidInput() {
        var issue by mutableStateOf(R.string.camera_unavailable)
        val actions = mutableListOf<String>()
        compose.setContent {
            RetailTheme {
                ScanIssue(
                    reason = issue,
                    dismiss = { actions.add("dismiss") },
                    manual = { actions.add("manual") },
                    retry = { actions.add("retry") },
                    settings = { actions.add("settings") },
                )
            }
        }
        val app = InstrumentationRegistry.getInstrumentation().targetContext
        compose.onNodeWithText(app.getString(R.string.camera_settings)).performClick()
        compose.runOnIdle { issue = R.string.scan_invalid }
        compose.onNodeWithText(app.getString(R.string.camera_settings)).assertDoesNotExist()
        compose.onNodeWithText(app.getString(R.string.retry)).performClick()
        compose.runOnIdle { issue = R.string.scanner_unavailable }
        compose.onNodeWithText(app.getString(R.string.manual_barcode)).performClick()
        compose.runOnIdle { check(actions == listOf("dismiss", "settings", "dismiss", "retry", "dismiss", "manual")) }
    }

    @Test
    fun accessibleProductCardIncludesNameBarcodePriceQuantityAndUnit() {
        val item = Product("item", "Rice", "001", "KG", "2.75".toBigDecimal(), "105.50".toBigDecimal(), "inStock", true)
        state = ProductsState(rows = listOf(item), total = 1)
        setup()
        val card = compose.onNodeWithText(item.name).fetchSemanticsNode()
        val values = card.config[SemanticsProperties.Text].map { it.text }
        val app = InstrumentationRegistry.getInstrumentation().targetContext
        val price = NumberFormat.getCurrencyInstance(Locale.forLanguageTag("en-IN")).format(item.unitPrice)
        check(values.containsAll(listOf(item.name, item.barcode)))
        check(values.any { it.contains(app.getString(R.string.product_unit_price)) && it.contains(price) })
        check(values.any { it.contains(app.getString(R.string.product_current_stock)) && it.contains("2.75 KG") })
    }

    @Test
    fun pendingReconciliationOffersRetryAfterCooldown() {
        state =
            ProductsState(
                edit = ProductEdit(ProductDraft(name = "Rice", barcode = "001"), "submitted"),
                error = Problem(R.string.throttled),
                cooling = true,
            )
        setup()
        val retry = compose.onNodeWithTag("product-retry")
        retry.assertIsDisplayed().assertIsNotEnabled()
        compose.runOnIdle { state = state.copy(cooling = false) }
        retry.performClick()
        compose.runOnIdle { check(refreshes == 1) }
    }

    @Test
    fun typedUnitSelectsTheMatchingChipDespiteCaseAndSpaces() {
        state = ProductsState(edit = ProductEdit(ProductDraft(unit = "kg ")), mode = SalesMode.Regular)
        setup()
        compose.onNodeWithText("KG").performScrollTo().assertIsSelected()
    }

    @Test
    fun paginationDisablesBothButtonsWhileTheCatalogueIsBusy() {
        val page = ProductsState(page = 2, hasNext = true, total = 47)
        state = page
        setup()
        val app = InstrumentationRegistry.getInstrumentation().targetContext
        val previous = compose.onNodeWithText(app.getString(R.string.product_prev))
        val next = compose.onNodeWithText(app.getString(R.string.product_next))
        previous.assertIsEnabled()
        next.assertIsEnabled()
        for (busy in listOf(page.copy(loading = true), page.copy(saving = true), page.copy(cooling = true))) {
            compose.runOnIdle { state = busy }
            previous.assertIsNotEnabled()
            next.assertIsNotEnabled()
        }
        compose.runOnIdle { state = page }
        previous.assertIsEnabled()
        next.assertIsEnabled()
    }
}
