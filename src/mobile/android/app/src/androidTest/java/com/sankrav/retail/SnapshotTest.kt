package com.sankrav.retail

import android.graphics.Bitmap
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.asAndroidBitmap
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.FontScale
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.Locales
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.then
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.intl.LocaleList
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.core.graphics.get
import androidx.test.platform.app.InstrumentationRegistry
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Shop
import com.sankrav.retail.core.ui.ControlGallery
import com.sankrav.retail.features.auth.AuthState
import com.sankrav.retail.features.auth.AuthStep
import com.sankrav.retail.features.shops.ShopState
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.trial.BillingDraft
import com.sankrav.retail.features.trial.BillingState
import com.sankrav.retail.features.trial.LinkStep
import com.sankrav.retail.features.trial.Preview
import com.sankrav.retail.features.trial.TrialPolicy
import com.sankrav.retail.features.trial.TrialState
import com.sankrav.retail.theme.Appearance
import com.sankrav.retail.theme.Brightness
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.RetailTheme
import com.sankrav.retail.theme.WebTokens
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import java.io.File

internal class SnapshotTest {
    @get:Rule
    val compose = createComposeRule()

    private val events = RetailEvents({}, {}, {}, {}, {})
    private val owner = Account("owner", "session", "shop", listOf(Shop("shop", "Test Store", "Owner")), 1)
    private val sizes = listOf(DpSize(360.dp, 820.dp), DpSize(960.dp, 840.dp))
    private val languages = listOf("bn-IN", "en-IN", "gu-IN", "hi-IN", "kn-IN", "ml-IN", "mr-IN", "ta-IN", "te-IN")
    private val policy = TrialPolicy("id", 2, "trial-v1", 5, 1, false)
    private val preview = Preview("shop", policy, true, null, "2030-01-01T00:00:00Z", 1)
    private val pages =
        mapOf(
            "gallery" to null,
            "login" to Stage.Auth(),
            "register" to Stage.Auth(AuthState(AuthStep.Register)),
            "recovery" to Stage.Auth(AuthState(AuthStep.Forgot)),
            "verification" to Stage.Auth(AuthState(AuthStep.VerifyEmail)),
            "shop" to Stage.Setup(ShopState(ShopStep.Details)),
            "billing" to Stage.Billing(BillingState(BillingDraft.begin(LinkStep.Choose, ""))),
            "trial" to Stage.Trial(TrialState.Offer(preview)),
        )

    private val problems = mutableSetOf<String>()
    private var page by mutableStateOf("login")
    private var size by mutableStateOf(sizes.first())
    private var textScale by mutableFloatStateOf(1f)
    private var language by mutableStateOf("en-IN")
    private var appearance by mutableStateOf(Appearance())

    private fun setup() {
        compose.setContent {
            val config =
                DeviceConfigurationOverride.ForcedSize(size) then
                    DeviceConfigurationOverride.FontScale(textScale) then
                    DeviceConfigurationOverride.Locales(LocaleList(language))
            DeviceConfigurationOverride(config) {
                RetailTheme(appearance) {
                    val stage = pages.getValue(page)
                    Surface(Modifier.testTag("snapshot"), color = LocalBrand.current.bg) {
                        key(page) {
                            if (stage == null) {
                                ControlGallery()
                            } else {
                                val user = if (stage is Stage.Auth) null else owner
                                val state = RetailState(stage = stage, account = user, appearance = appearance)
                                WindowContent(state, events, null)
                            }
                        }
                    }
                }
            }
        }
    }

    @Test
    fun brandAndControlsMatchGeneratedPalettesAcrossFormFactors() {
        setup()
        for (palette in WebTokens.palettes.keys) {
            for (dark in listOf(false, true)) {
                val mode = if (dark) Brightness.Dark else Brightness.Light
                val variant = Appearance(palette, mode)
                for (dimensions in sizes) {
                    verifyScreens(variant, dimensions)
                }
            }
        }
    }

    private fun verifyScreens(
        variant: Appearance,
        dimensions: DpSize,
    ) {
        val expected = WebTokens.resolve(variant.palette, variant.mode == Brightness.Dark)
        for (name in pages.keys) {
            compose.runOnIdle {
                size = dimensions
                appearance = variant
                page = name
            }
            val snapshot = screenshot("$name-${variant.palette}-${variant.mode}-${size.width.value.toInt()}")
            if (name == "login") assertEquals(expected.bg.toArgb(), snapshot[2, 2])
        }
    }

    @Test
    fun everyLocaleAllowsLargeTextAndFullHitAreas() {
        setup()
        for (locale in languages) {
            for (dimensions in sizes) {
                for (name in pages.keys) {
                    compose.runOnIdle {
                        language = locale
                        textScale = 2f
                        size = dimensions
                        page = name
                    }
                    compose.waitForIdle()
                    verifyTextAndTargets()
                    screenshot("$name-$locale-large-${dimensions.width.value.toInt()}")
                }
            }
        }
        assertTrue(problems.take(20).joinToString("\n"), problems.isEmpty())
    }

    @Test
    fun clippedTextOverlappingAndSmallTargetsAreRejected() {
        compose.setContent {
            Box(Modifier.size(220.dp)) {
                Text(
                    text = "Deliberately clipped fixture",
                    modifier = Modifier.width(36.dp),
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
                Box(Modifier.offset(y = 60.dp).size(48.dp).clickable { })
                Box(Modifier.offset(x = 24.dp, y = 60.dp).size(48.dp).clickable { })
                Box(Modifier.offset(y = 145.dp).size(20.dp).clickable { })
            }
        }
        verifyTextAndTargets()
        assertTrue(problems.any { "clipping" in it })
        assertTrue(problems.any { "overlap" in it })
        assertTrue(problems.any { "target" in it })
    }

    private fun verifyTextAndTargets() {
        val labels = SemanticsMatcher.keyIsDefined(SemanticsActions.GetTextLayoutResult)
        val text = compose.onAllNodes(labels, useUnmergedTree = true).fetchSemanticsNodes()
        assertTrue(text.isNotEmpty())
        val controls = compose.onAllNodes(hasClickAction()).fetchSemanticsNodes()
        assertTrue(controls.isNotEmpty())
        compose.runOnIdle {
            for (node in text) {
                val results = mutableListOf<TextLayoutResult>()
                val obtained =
                    node.config
                        .getOrNull(SemanticsActions.GetTextLayoutResult)
                        ?.action
                        ?.invoke(results)
                assertTrue("$page $language missing text layout", obtained == true && results.isNotEmpty())
                for (layout in results.filter(::clipsText)) {
                    val right = (0 until layout.lineCount).maxOf(layout::getLineRight)
                    val detail = "${layout.size} right=$right truncated=${layout.didOverflowHeight}"
                    problems += "clipping $page $language ${size.width} $detail ${layout.layoutInput.text.text.take(50)}"
                }
            }
            val targets = controls.filterNot { it.touchBoundsInRoot.isEmpty }
            if (targets.indices.any { i -> targets.drop(i + 1).any { overlaps(targets[i], it) } }) {
                problems += "$page $language overlap"
            }
            for (node in controls) {
                val minimum = 48 * node.layoutInfo.density.density - 1
                // Scroll clipping is separate from the control's footprint. Check actual hit
                // geometry for fully visible controls and retain the small-layout negative case.
                val visible = node.boundsInRoot
                val complete = visible.height + 1 >= node.size.height && visible.width + 1 >= node.size.width
                val touch = node.touchBoundsInRoot
                if (complete && (touch.height < minimum || touch.width < minimum)) {
                    problems += "$page $language hit target below $minimum"
                }
                if (node.size.height < minimum || node.size.width < minimum) {
                    problems += "$page $language target ${node.size} min $minimum"
                }
            }
        }
    }

    private fun overlaps(
        first: SemanticsNode,
        second: SemanticsNode,
    ): Boolean {
        if (!first.touchBoundsInRoot.overlaps(second.touchBoundsInRoot)) return false
        return !isPasswordAction(first, second) && !isPasswordAction(second, first)
    }

    // Material exposes the whole secure field and its trailing button as nested touch targets.
    private fun isPasswordAction(
        field: SemanticsNode,
        action: SemanticsNode,
    ): Boolean {
        if (SemanticsProperties.Password !in field.config || action.parent?.id != field.id) return false
        if (action.config.getOrNull(SemanticsProperties.Role) != Role.Button) return false
        val outer = field.touchBoundsInRoot
        val inner = action.touchBoundsInRoot
        val minimum = 48 * field.layoutInfo.density.density - 1
        // Forced display sizes can round the expanded touch area outwards by a fraction of a pixel.
        val atEdge = inner.left <= outer.left + 1 || inner.right >= outer.right - 1
        return atEdge && outer.inflate(1f).intersect(inner) == inner && outer.width - inner.width >= minimum
    }

    private fun clipsText(layout: TextLayoutResult): Boolean {
        // MultiParagraph can use all available width even when a shorter label wraps its own content.
        // Check the rendered line extents, not the unused width (reported as didOverflowWidth).
        if (layout.didOverflowHeight || layout.multiParagraph.didExceedMaxLines) return true
        return (0 until layout.lineCount).any { line ->
            layout.isLineEllipsized(line) ||
                layout.getLineLeft(line) < -0.5f ||
                layout.getLineRight(line) > layout.size.width + 0.5f
        }
    }

    private fun screenshot(fileName: String): Bitmap {
        val image = compose.onNodeWithTag("snapshot").captureToImage(timeoutMillis = 5_000)
        val pixels = image.asAndroidBitmap()
        val folder =
            InstrumentationRegistry.getArguments().getString("additionalTestOutputDir")
                ?: checkNotNull(InstrumentationRegistry.getInstrumentation().targetContext.getExternalFilesDir(null)).path
        // A reused emulator can retain images owned by an earlier installation.
        val png = File.createTempFile("$fileName-", ".png", File(folder))
        png.outputStream().use { assertTrue(pixels.compress(Bitmap.CompressFormat.PNG, 100, it)) }
        assertTrue(png.length() > 0)
        return pixels
    }
}
