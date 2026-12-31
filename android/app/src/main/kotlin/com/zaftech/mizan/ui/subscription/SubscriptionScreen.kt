package com.zaftech.mizan.ui.subscription

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.AssistantUsage
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.MySubscription
import com.zaftech.mizan.api.Payment
import com.zaftech.mizan.ui.Allowances
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Heading
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.atStart
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.money
import com.zaftech.mizan.ui.settings.dayOf
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

/** [payments] is null when the payment company does not answer, without which the rest is still true. */
data class SubscriptionPage(val mine: MySubscription, val usage: AssistantUsage, val payments: List<Payment>?)

class SubscriptionViewModel(private val api: MizanApi) : LoadingViewModel<SubscriptionPage>() {
    private val _invoice = MutableStateFlow<String?>(null)

    /** The address of the invoice that was asked for, which is good for a short time. */
    val invoice: StateFlow<String?> = _invoice.asStateFlow()

    override suspend fun load(): SubscriptionPage = coroutineScope {
        val usage = async { api.assistantUsage() }
        val mine = api.subscription()
        SubscriptionPage(mine, usage.await(), if (mine.hasBillingAccount) payments() else emptyList())
    }

    private suspend fun payments(): List<Payment>? = try {
        api.payments()
    } catch (e: ApiException) {
        if (e.status < SERVER_ERRORS) throw e
        null
    }

    fun cancel() = change { api.cancelSubscription() }

    fun keep() = change { api.keepSubscription() }

    fun openInvoice(payment: Payment) = change { _invoice.value = api.invoice(payment.id) }

    fun invoiceOpened() {
        _invoice.value = null
    }

    private companion object {
        const val SERVER_ERRORS = 500
    }
}

/**
 * The plan and what was paid. Google Play does not let an app lead to another shop than its own,
 * so this page neither sells a plan nor links to where one is sold.
 */
@Composable
fun SubscriptionScreen(state: Loaded<SubscriptionPage>, model: SubscriptionViewModel, onBack: () -> Unit) {
    var cancelling by remember { mutableStateOf(false) }
    LoadedPage(stringResource(R.string.subscription), state, onBack, model::refresh) { page ->
        item("plan") { Plan(page.mine) }
        if (page.mine.canManage) {
            item("change") {
                if (page.mine.cancelsAt == null) {
                    QuietButton(stringResource(R.string.cancel_subscription), { cancelling = true }, Modifier.atStart(), enabled = !state.changing)
                } else {
                    PrimaryButton(stringResource(R.string.keep_subscription), model::keep, enabled = !state.changing)
                }
            }
        }
        item("allowance") {
            Heading(R.string.todays_allowance)
            Allowances(page.usage)
        }
        if (page.payments == null || page.payments.isNotEmpty() || page.mine.hasBillingAccount) {
            item("payments") {
                Heading(R.string.payments)
                if (page.payments.isNullOrEmpty()) {
                    MutedText(stringResource(if (page.payments == null) R.string.payments_missing else R.string.no_payments))
                }
            }
        }
        items(page.payments.orEmpty(), key = Payment::id) { payment -> PaymentRow(payment) { model.openInvoice(payment) } }
    }
    val mine = state.value?.mine
    if (cancelling && mine != null) {
        val end = mine.nextBilledAt ?: mine.currentPeriodEnd
        RemoveDialog(
            stringResource(R.string.cancel_pro),
            if (end == null) stringResource(R.string.cancel_pro_body) else stringResource(R.string.cancel_pro_body_until, dateOf(end)),
            onConfirm = {
                cancelling = false
                model.cancel()
            },
            onDismiss = { cancelling = false },
            confirm = stringResource(R.string.cancel_subscription),
            dismiss = stringResource(R.string.keep_pro),
        )
    }
}

@Composable
private fun Plan(mine: MySubscription) = Column(Modifier.padding(bottom = 8.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
    val name = when {
        mine.isLifetime -> stringResource(R.string.lifetime_pro)
        mine.isPro || mine.canManage -> mine.planName ?: stringResource(R.string.pro)
        else -> stringResource(R.string.free)
    }
    Row(Modifier.fillMaxWidth().semantics(mergeDescendants = true) {}, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        Text(name, Modifier.weight(1f).alignByBaseline(), style = MaterialTheme.typography.titleLarge)
        val cents = mine.amountCents
        val currency = mine.currency
        if (mine.canManage && cents != null && currency != null) {
            val each = if (mine.interval == MySubscription.YEARLY) R.string.each_year else R.string.each_month
            Text(stringResource(each, amount(cents, currency)), Modifier.alignByBaseline(), style = MaterialTheme.typography.labelLarge)
        }
    }
    whatComes(mine)?.let { MutedText(it) }
    if (mine.status == MySubscription.UNPAID) {
        Text(stringResource(R.string.payment_failed_detail), color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodyMedium)
    }
    MutedText(stringResource(if (mine.isPro) R.string.pro_has else R.string.free_has), Modifier.padding(top = 4.dp))
}

/** What happens to the plan next, and when. */
@Composable
private fun whatComes(mine: MySubscription): String? {
    if (!mine.canManage) return null
    val (text, time) = when {
        mine.cancelsAt != null -> R.string.pro_ends to mine.cancelsAt
        mine.status == MySubscription.TRIAL && mine.trialEndsAt != null -> R.string.trial_until to mine.trialEndsAt
        mine.nextBilledAt != null -> R.string.renews_on to mine.nextBilledAt
        mine.currentPeriodEnd != null -> R.string.paid_until to mine.currentPeriodEnd
        else -> return null
    }
    return stringResource(text, dateOf(time))
}

@Composable
private fun PaymentRow(payment: Payment, onInvoice: () -> Unit) {
    val date = payment.billedAt?.let { dateOf(it) } ?: stringResource(R.string.payment_pending)
    val invoice = payment.invoiceNumber?.let { stringResource(R.string.invoice_number, it) } ?: stringResource(R.string.no_invoice)
    val detail = if (payment.status == MySubscription.UNPAID) stringResource(R.string.payment_failed, invoice) else invoice
    val total = amount(payment.totalCents, payment.currency)
    if (payment.invoiceNumber != null) return LinkRow(date, detail, onInvoice, trailing = total)
    Column(Modifier.semantics(mergeDescendants = true) {}) {
        HairRule()
        Row(Modifier.fillMaxWidth().padding(vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            Column(Modifier.weight(1f)) {
                Text(date, style = MaterialTheme.typography.labelLarge)
                MutedText(detail)
            }
            Text(total, style = MaterialTheme.typography.labelLarge)
        }
    }
}

@Composable
private fun dateOf(time: String) = dateText(dayOf(time), "dMMMy")

private fun amount(cents: Int, currency: String) = money(cents / 100.0, currency)
