package com.sankrav.retail.features.products

import android.Manifest
import android.content.ActivityNotFoundException
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.provider.Settings
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.camera.compose.CameraXViewfinder
import androidx.camera.core.CameraSelector
import androidx.camera.core.CameraState
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageProxy
import androidx.camera.core.InitializationException
import androidx.camera.core.Preview
import androidx.camera.core.SurfaceRequest
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.lifecycle.awaitInstance
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.Icon
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import androidx.lifecycle.Observer
import androidx.lifecycle.compose.LocalLifecycleOwner
import com.sankrav.retail.R
import com.sankrav.retail.theme.Scale
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import java.util.concurrent.Executors

@Composable
internal fun ScanButton(
    enabled: Boolean,
    send: (ProductAction) -> Unit,
    manual: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val context = LocalContext.current
    var open by rememberSaveable { mutableStateOf(false) }
    var error by rememberSaveable { mutableStateOf<Int?>(null) }
    val permission =
        rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
            if (granted) open = true else error = R.string.camera_unavailable
        }
    val scanLabel = stringResource(R.string.scan_product)
    val scan = {
        if (context.checkSelfPermission(Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) {
            open = true
        } else {
            permission.launch(Manifest.permission.CAMERA)
        }
    }
    FilledTonalButton(
        onClick = scan,
        enabled = enabled,
        modifier = modifier.heightIn(min = Scale.control).testTag("product-scan").semantics { contentDescription = scanLabel },
        contentPadding = PaddingValues(horizontal = Scale.field, vertical = Scale.sm),
    ) {
        Icon(painterResource(R.drawable.ic_scan_barcode), null, Modifier.size(Scale.icon))
        Text(stringResource(R.string.product_scan_short), modifier = Modifier.padding(start = Scale.sm))
    }
    if (open) {
        ScanDialog(close = { open = false }) { raw ->
            if (!open) return@ScanDialog
            open = false
            val code = raw?.scannedBarcode()
            when {
                raw == null -> error = R.string.scanner_unavailable
                code == null -> error = R.string.scan_invalid
                else -> send(ProductAction.Scan(code))
            }
        }
    }
    error?.let { reason ->
        ScanIssue(
            reason = reason,
            dismiss = { error = null },
            manual = manual,
            retry = scan,
            settings = {
                val uri = Uri.fromParts("package", context.packageName, null)
                try {
                    context.startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, uri))
                } catch (_: ActivityNotFoundException) {
                    error = R.string.scanner_unavailable
                } catch (_: SecurityException) {
                    error = R.string.scanner_unavailable
                }
            },
        )
    }
}

@Composable
internal fun ScanIssue(
    reason: Int,
    dismiss: () -> Unit,
    manual: () -> Unit,
    retry: () -> Unit,
    settings: () -> Unit,
) {
    val denied = reason == R.string.camera_unavailable
    val unavailable = reason == R.string.scanner_unavailable
    val primary =
        when {
            denied -> R.string.camera_settings
            unavailable -> R.string.manual_barcode
            else -> R.string.retry
        }
    AlertDialog(
        onDismissRequest = dismiss,
        icon = { Icon(painterResource(R.drawable.ic_scan_barcode), null) },
        title = { Text(stringResource(if (denied) R.string.camera_denied else R.string.scanner_title)) },
        text = { Text(stringResource(reason)) },
        confirmButton = {
            TextButton(
                onClick = {
                    dismiss()
                    when {
                        denied -> settings()
                        unavailable -> manual()
                        else -> retry()
                    }
                },
            ) { Text(stringResource(primary)) }
        },
        dismissButton = {
            TextButton(onClick = {
                dismiss()
                if (!unavailable) manual()
            }) { Text(stringResource(if (unavailable) R.string.close else R.string.manual_barcode)) }
        },
    )
}

@Composable
private fun ScanDialog(
    close: () -> Unit,
    finish: (String?) -> Unit,
) {
    Dialog(onDismissRequest = close, properties = DialogProperties(usePlatformDefaultWidth = false)) {
        Surface(Modifier.fillMaxSize()) {
            Column(Modifier.safeDrawingPadding()) {
                Row(Modifier.fillMaxWidth().padding(Scale.field), verticalAlignment = Alignment.CenterVertically) {
                    Text(stringResource(R.string.scanner_title), Modifier.weight(1f))
                    TextButton(onClick = close, modifier = Modifier.testTag("scan-cancel")) { Text(stringResource(R.string.cancel)) }
                }
                BarcodeCamera(finish)
            }
        }
    }
}

@Composable
private fun BarcodeCamera(finish: (String?) -> Unit) {
    val context = LocalContext.current
    val owner = LocalLifecycleOwner.current
    val complete by rememberUpdatedState(finish)
    var surface by remember { mutableStateOf<SurfaceRequest?>(null) }
    LaunchedEffect(owner, context) {
        try {
            val provider = ProcessCameraProvider.awaitInstance(context)
            val preview = Preview.Builder().build()
            preview.setSurfaceProvider { surface = it }
            val analysis = ImageAnalysis.Builder().setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST).build()
            val executor = Executors.newSingleThreadExecutor()
            val decoder = BarcodeDecoder()
            val errors =
                Observer<CameraState> { state ->
                    if (state.error?.type == CameraState.ErrorType.CRITICAL) complete(null)
                }
            try {
                analysis.setAnalyzer(executor) { frame ->
                    val value = decodeFrame(decoder, frame)
                    if (value != null) launch { if (isActive) complete(value) }
                }
                val camera = provider.bindToLifecycle(owner, CameraSelector.DEFAULT_BACK_CAMERA, preview, analysis)
                val states = camera.cameraInfo.cameraState
                states.observe(owner, errors)
                try {
                    awaitCancellation()
                } finally {
                    states.removeObserver(errors)
                }
            } finally {
                analysis.clearAnalyzer()
                provider.unbind(preview, analysis)
                executor.shutdown()
            }
        } catch (_: InitializationException) {
            complete(null)
        } catch (_: IllegalArgumentException) {
            complete(null)
        } catch (_: IllegalStateException) {
            if (isActive) complete(null)
        } catch (_: SecurityException) {
            complete(null)
        }
    }
    val request = surface
    if (request == null) {
        Column(
            Modifier.fillMaxSize(),
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(Scale.gap, Alignment.CenterVertically),
        ) {
            CircularProgressIndicator()
            Text(stringResource(R.string.scanner_starting))
        }
    } else {
        CameraXViewfinder(
            surfaceRequest = request,
            modifier = Modifier.fillMaxSize(),
            isTapToFocusEnabled = true,
            isPinchToZoomEnabled = true,
        )
    }
}

private fun decodeFrame(
    decoder: BarcodeDecoder,
    frame: ImageProxy,
): String? =
    try {
        val plane = frame.planes.first()
        decoder.decode(plane.buffer, frame.width, frame.height, plane.rowStride, frame.imageInfo.rotationDegrees % 180 != 0)
    } finally {
        frame.close()
    }
