package com.kaanbrkyldz.halisaha

import android.content.Context
import androidx.core.content.edit
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow

/** Tek doğru kaynak: uygulama ekranı, widget, bildirim ve sesli komut buradan okur ve buraya yazar. */
object Store {
    private var flow: MutableStateFlow<State>? = null

    private fun prefs(context: Context) =
        context.applicationContext.getSharedPreferences("mac", Context.MODE_PRIVATE)

    @Synchronized
    private fun mutable(context: Context): MutableStateFlow<State> = flow ?: MutableStateFlow(
        prefs(context).getString("state", null)?.let(State::fromJson) ?: State()
    ).also { flow = it }

    fun state(context: Context): StateFlow<State> = mutable(context)

    @Synchronized
    fun update(context: Context, change: (State) -> State) {
        val current = mutable(context)
        val next = change(current.value)
        if (next == current.value) return
        // Widget'tan gelen basıştan hemen sonra süreç kapatılabilir; bu yüzden beklemeden diske yaz.
        prefs(context).edit(commit = true) { putString("state", next.toJson()) }
        current.value = next
        ScoreWidget.refresh(context)
        MatchNotification.refresh(context)
    }
}
