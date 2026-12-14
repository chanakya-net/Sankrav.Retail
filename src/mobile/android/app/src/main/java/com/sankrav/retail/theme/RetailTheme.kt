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
    val xs = 4.dp
    val sm = 8.dp
    val field = 12.dp
    val gap = 16.dp
    val gutter = 20.dp
    val section = 24.dp
    val wide = 32.dp
    val swatch = 14.dp
    val stepHeight = 6.dp
    val icon = 20.dp
    val iconLg = 24.dp
    val badge = 40.dp
    val symbol = 40.dp
    val target = 48.dp
    val control = 52.dp
    val hero = 112.dp
    val railWidth = 224.dp
    val segmentedMin = 300.dp
    val compact = 320.dp
    val form = 472.dp
    val twoColumnMin = 560.dp
    val expandedForm = 760.dp
    val twoPaneWidth = 840.dp
    val short = 420.dp
    val pill = CircleShape
    val chip = RoundedCornerShape(WebTokens.radiusSm.dp)
    val corner = RoundedCornerShape(WebTokens.radiusMd.dp)
    val card = RoundedCornerShape(WebTokens.radiusXl.dp)
    val dialog = RoundedCornerShape(28.dp)
}

private val display = FontFamily(Font(R.font.plus_jakarta_sans))
private val body = FontFamily(Font(R.font.ibm_plex_sans))

private fun title(
    size: Int,
    height: Int,
) = TextStyle(fontFamily = display, fontWeight = FontWeight.Bold, fontSize = size.sp, lineHeight = height.sp)

private fun copy(
    size: Int,
    height: Int,
    weight: FontWeight = FontWeight.Normal,
) = TextStyle(fontFamily = body, fontWeight = weight, fontSize = size.sp, lineHeight = height.sp)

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
    CompositionLocalProvider(LocalBrand provides colors) {
        MaterialTheme(colorScheme = roles, typography = type, shapes = shapes, content = content)
    }
}
