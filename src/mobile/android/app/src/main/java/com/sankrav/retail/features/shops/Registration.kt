package com.sankrav.retail.features.shops

import com.sankrav.retail.core.GstStates
import com.sankrav.retail.core.isValidGstin

internal val gstStates = GstStates.all

internal fun String.isRegistration(): Boolean = isValidGstin()
