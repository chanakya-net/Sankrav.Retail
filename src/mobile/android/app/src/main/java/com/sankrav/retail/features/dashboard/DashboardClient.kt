package com.sankrav.retail.features.dashboard

import com.sankrav.retail.R
import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.ScopeChanged
import com.sankrav.retail.core.session.SessionExpired
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.core.ui.safeProblem
import java.io.IOException
import java.time.LocalDate

internal sealed interface DashboardLoadResult {
    data class Loaded(
        val overview: DashboardOverviewDto,
    ) : DashboardLoadResult

    data class Failed(
        val problem: Problem,
        val accessDenied: Boolean = false,
    ) : DashboardLoadResult

    data class Expired(
        val problem: Problem = Problem(R.string.session_expired),
    ) : DashboardLoadResult

    data object ScopeDropped : DashboardLoadResult
}

internal class DashboardClient(
    private val api: MerchantApi,
    private val sessions: Sessions,
) {
    suspend fun load(
        account: Account,
        from: LocalDate,
        to: LocalDate,
    ): DashboardOverviewDto {
        val path = "dashboard?from=$from&to=$to"
        val result = sessions.read(account) { token -> api.get<DashboardOverviewDto>(path, token) }
        if (result.startDate != from.toString() || result.endDate != to.toString()) throw ProtocolFailure()
        return result.copy(zone = account.activeShop?.zone ?: throw ProtocolFailure())
    }

    suspend fun fetch(
        account: Account,
        from: LocalDate,
        to: LocalDate,
    ): DashboardLoadResult =
        try {
            DashboardLoadResult.Loaded(load(account, from, to))
        } catch (error: ApiFailure) {
            if (error.status == 401) {
                DashboardLoadResult.Expired()
            } else {
                DashboardLoadResult.Failed(error.safeProblem(), accessDenied = error.status == 403)
            }
        } catch (failure: SessionExpired) {
            DashboardLoadResult.Expired(failure.problem)
        } catch (_: ScopeChanged) {
            DashboardLoadResult.ScopeDropped
        } catch (_: StorageFailure) {
            if (!sessions.hasSession()) {
                DashboardLoadResult.Expired(Problem(R.string.storage_unavailable))
            } else {
                DashboardLoadResult.Failed(Problem(R.string.storage_unavailable))
            }
        } catch (_: ProtocolFailure) {
            DashboardLoadResult.Failed(Problem(R.string.dashboard_load_failed))
        } catch (_: IOException) {
            DashboardLoadResult.Failed(Problem(R.string.offline))
        }
}

internal fun beginDashboardLoad(
    role: String?,
    current: DashboardState,
    today: LocalDate,
): Pair<DashboardState, DashboardRange?> {
    if (!isDashboardRoleAllowed(role)) return DashboardState(restricted = true) to null
    val range =
        resolveDateRange(current.period, today, current.customFrom, current.customTo)
            ?: return current.copy(loading = false, overview = null) to null
    return current.copy(loading = true, restricted = false, error = null, overview = current.overviewFor(range)) to range
}

internal fun applyDashboardLoad(
    current: DashboardState,
    result: DashboardLoadResult,
): DashboardState =
    when (result) {
        is DashboardLoadResult.Loaded -> {
            current.copy(loading = false, error = null, overview = result.overview, alertsPage = 1)
        }

        is DashboardLoadResult.Failed -> {
            current.copy(loading = false, error = result.problem, overview = current.overview.takeUnless { result.accessDenied })
        }

        is DashboardLoadResult.Expired, DashboardLoadResult.ScopeDropped -> {
            current.copy(loading = false, overview = null)
        }
    }
