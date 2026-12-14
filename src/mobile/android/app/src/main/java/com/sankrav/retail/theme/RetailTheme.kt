package com.sankrav.retail.theme

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.sankrav.retail.R

internal object Scale {
    val none = 0.dp
    val stroke = 1.dp
    val strokeStrong = 1.5.dp
    val indicatorWidth = 3.dp
    val xs = 4.dp
    val pillPad = 3.dp
    val attentionDot = 7.dp
    val sm = 8.dp
    val tilePad = 11.dp
    val field = 12.dp
    val cardPad = 14.dp
    val gap = 16.dp
    val treeIndent = 16.dp
    val gutter = 20.dp
    val section = 24.dp
    val hingeGap = 24.dp
    val iconTile = 26.dp
    val wide = 32.dp
    val swatch = 14.dp
    val chartSwatch = 9.dp
    val stepHeight = 6.dp
    val barMin = 6.dp
    val barWidth = 12.dp
    val barHeight = 112.dp
    val fabClearance = 84.dp
    val segmentHeight = 36.dp
    val progressHeight = 6.dp
    val timelineDot = 9.dp
    val railSlim = 76.dp
    val railSlimWide = 88.dp
    val railFab = 46.dp
    val railPillWidth = 48.dp
    val railPillHeight = 28.dp
    val periodBarWidth = 308.dp
    val iconSm = 16.dp
    val icon = 20.dp
    val iconLg = 24.dp
    val badge = 40.dp
    val symbol = 40.dp
    val target = 48.dp
    val control = 52.dp
    val hero = 112.dp
    val railWidth = 224.dp
    val railWide = 264.dp
    val segmentedTwoMin = 216.dp
    val segmentedMin = 300.dp
    val factsThreeColMin = 300.dp
    val compact = 320.dp
    val form = 472.dp
    val twoColumnMin = 560.dp
    val mediumBreakpoint = 600.dp
    val expandedForm = 760.dp
    val twoPaneWidth = 840.dp
    val short = 420.dp
    val pill = CircleShape
    val barShape = RoundedCornerShape(topStart = 4.dp, topEnd = 4.dp, bottomStart = 1.dp, bottomEnd = 1.dp)
    val chip = RoundedCornerShape(WebTokens.radiusSm.dp)
    val iconTileShape = RoundedCornerShape(7.dp)
    val corner = RoundedCornerShape(WebTokens.radiusMd.dp)
    val tile = RoundedCornerShape(WebTokens.radiusLg.dp)
    val card = RoundedCornerShape(WebTokens.radiusXl.dp)
    val dialog = RoundedCornerShape(28.dp)
}

private val displayFont = FontFamily(Font(R.font.plus_jakarta_sans))
private val bodyFont = FontFamily(Font(R.font.ibm_plex_sans))

internal object DashboardType {
    val heroValue =
        TextStyle(
            fontFamily = displayFont,
            fontWeight = FontWeight.ExtraBold,
            fontSize = 19.sp,
            lineHeight = 23.sp,
            fontFeatureSettings = "tnum",
        )
    val kpiValue =
        TextStyle(
            fontFamily = displayFont,
            fontWeight = FontWeight.Bold,
            fontSize = 16.sp,
            lineHeight = 20.sp,
            fontFeatureSettings = "tnum",
        )
    val econValue =
        TextStyle(
            fontFamily = displayFont,
            fontWeight = FontWeight.Bold,
            fontSize = 13.5.sp,
            lineHeight = 18.sp,
            fontFeatureSettings = "tnum",
        )
    val sectionTitle =
        TextStyle(
            fontFamily = displayFont,
            fontWeight = FontWeight.Bold,
            fontSize = 14.5.sp,
            lineHeight = 19.sp,
        )
    val body =
        TextStyle(
            fontFamily = bodyFont,
            fontWeight = FontWeight.Normal,
            fontSize = 12.5.sp,
            lineHeight = 17.sp,
        )
    val bodyStrong =
        TextStyle(
            fontFamily = bodyFont,
            fontWeight = FontWeight.SemiBold,
            fontSize = 12.5.sp,
            lineHeight = 17.sp,
            fontFeatureSettings = "tnum",
        )
    val label =
        TextStyle(
            fontFamily = bodyFont,
            fontWeight = FontWeight.Medium,
            fontSize = 12.sp,
            lineHeight = 16.sp,
        )
    val micro =
        TextStyle(
            fontFamily = bodyFont,
            fontWeight = FontWeight.Medium,
            fontSize = 11.sp,
            lineHeight = 14.sp,
            fontFeatureSettings = "tnum",
        )
    val microStrong =
        TextStyle(
            fontFamily = bodyFont,
            fontWeight = FontWeight.SemiBold,
            fontSize = 11.sp,
            lineHeight = 14.sp,
            fontFeatureSettings = "tnum",
        )
}

private fun title(
    size: Int,
    height: Int,
) = TextStyle(fontFamily = displayFont, fontWeight = FontWeight.Bold, fontSize = size.sp, lineHeight = height.sp)

private fun copy(
    size: Int,
    height: Int,
    weight: FontWeight = FontWeight.Normal,
) = TextStyle(fontFamily = bodyFont, fontWeight = weight, fontSize = size.sp, lineHeight = height.sp)

private val type =
    Typography(
        displayLarge = title(46, 58),
        displayMedium = title(40, 52),
        displaySmall = title(34, 46),
        headlineLarge = title(30, 40),
        headlineMedium = title(26, 36),
        headlineSmall = title(22, 32),
        titleLarge = title(21, 30),
        titleMedium = title(18, 26),
        titleSmall = title(16, 24),
        bodyLarge = copy(17, 26),
        bodyMedium = copy(16, 24),
        bodySmall = copy(14, 22),
        labelLarge = copy(16, 24, FontWeight.SemiBold),
        labelMedium = copy(14, 21, FontWeight.Medium),
        labelSmall = copy(13, 20, FontWeight.Medium),
    )

internal val LocalBrand = staticCompositionLocalOf { WebTokens.resolve(WebTokens.palettes.keys.first(), false) }
internal val LocalChartExpense = staticCompositionLocalOf { Color(0xFF047857) }

private fun chartExpenseColor(
    palette: String,
    dark: Boolean,
): Color =
    when (palette) {
        "indigo-ink", "graphite" -> if (dark) Color(0xFF5EEAD4) else Color(0xFF0D9488)
        "cobalt" -> if (dark) Color(0xFF5EEAD4) else Color(0xFF0F766E)
        "lagoon" -> if (dark) Color(0xFFFBBF24) else Color(0xFFD97706)
        else -> if (dark) Color(0xFF6EE7B7) else Color(0xFF047857)
    }

@Composable
internal fun RetailTheme(
    appearance: Appearance = Appearance(),
    content: @Composable () -> Unit,
) {
    val dark =
        when (appearance.mode) {
            Brightness.System -> isSystemInDarkTheme()
            Brightness.Light -> false
            Brightness.Dark -> true
        }
    val colors = WebTokens.resolve(appearance.palette, dark)
    val base = if (dark) darkColorScheme() else lightColorScheme()
    val roles =
        base.copy(
            primary = colors.primary,
            onPrimary = colors.primaryFg,
            primaryContainer = colors.primarySoft,
            onPrimaryContainer = colors.primaryInk,
            secondary = colors.primaryInk,
            onSecondary = colors.surface,
            secondaryContainer = colors.surface2,
            onSecondaryContainer = colors.ink,
            tertiary = colors.infoBg,
            onTertiary = colors.infoFg,
            background = colors.bg,
            onBackground = colors.ink,
            surface = colors.surface,
            surfaceContainerLowest = colors.surface,
            surfaceContainerLow = colors.bg,
            surfaceContainer = colors.surface2,
            surfaceContainerHigh = colors.surface3,
            surfaceContainerHighest = colors.surface3,
            surfaceVariant = colors.surface2,
            onSurface = colors.ink,
            onSurfaceVariant = colors.ink2,
            error = colors.danger,
            onError = colors.dangerOnSolid,
            errorContainer = colors.dangerBg,
            onErrorContainer = colors.dangerFg,
            outline = colors.muted,
            outlineVariant = colors.border,
            surfaceTint = colors.primary,
        )
    val shapes =
        Shapes(
            extraSmall = RoundedCornerShape(WebTokens.radiusXs.dp),
            small = Scale.chip,
            medium = Scale.corner,
            large = RoundedCornerShape(WebTokens.radiusLg.dp),
            extraLarge = Scale.card,
        )
    val expenseColor = chartExpenseColor(appearance.palette, dark)
    CompositionLocalProvider(LocalBrand provides colors, LocalChartExpense provides expenseColor) {
        MaterialTheme(colorScheme = roles, typography = type, shapes = shapes, content = content)
    }
}
