package com.kaanbrkyldz.halisaha

import android.appwidget.AppWidgetManager
import android.content.Context
import android.content.Intent
import android.view.LayoutInflater
import android.view.View
import android.widget.TextView
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import org.robolectric.shadows.ShadowLooper

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [28, 35])
class ScoreWidgetTest {
    private val context: Context = RuntimeEnvironment.getApplication()
    private lateinit var widget: View

    @Before fun setUp() {
        Store.update(context) { State().addPlayer("Ali", Team.BLACK).addPlayer("Can", Team.WHITE) }
        val shadow = shadowOf(AppWidgetManager.getInstance(context))
        val id = shadow.createWidget(ScoreWidget::class.java, R.layout.widget)
        widget = shadow.getViewFor(id)
        ScoreWidget.refresh(context)
    }

    /** Robolectric yayını alıcıya iletmez; widget'ın gönderdiğini burada gerçek alıcıya veriyoruz. */
    private fun tap(id: Int) {
        val app = shadowOf(RuntimeEnvironment.getApplication())
        app.clearBroadcastIntents()
        widget.findViewById<View>(id).performClick()
        ShadowLooper.idleMainLooper()
        val sent = app.broadcastIntents.single()
        assertEquals(ScoreWidget::class.java.name, sent.component?.className)
        ScoreWidget().onReceive(context, sent)
    }

    private fun shown(id: Int) = widget.findViewById<TextView>(id).text.toString()

    @Test fun `widget dugmeleri skoru degistirir ve ekrana yansir`() {
        tap(R.id.black_plus)
        tap(R.id.black_plus)
        tap(R.id.white_plus)
        tap(R.id.black_minus)
        assertEquals("1", shown(R.id.black_score))
        assertEquals("1", shown(R.id.white_score))
    }

    @Test fun `isim satiri parmakla basilacak kadar yuksek`() {
        for (layout in listOf(R.layout.widget_row_black, R.layout.widget_row_white)) {
            val row = LayoutInflater.from(context).inflate(layout, null)
            row.measure(View.MeasureSpec.UNSPECIFIED, View.MeasureSpec.UNSPECIFIED)
            assertTrue(row.measuredHeight >= 44 * context.resources.displayMetrics.density)
        }
    }

    @Test fun `isim basisi oyuncuya yazilir ve ekrana yansir`() {
        val can = Store.state(context).value.players.first { it.name == "Can" }
        ScoreWidget().onReceive(
            context,
            Intent(ScoreWidget.ACTION_PLAYER).putExtra(ScoreWidget.EXTRA_PLAYER, can.id),
        )
        assertEquals("1", shown(R.id.white_score))
        assertEquals(1, Store.state(context).value.goalsOf(can.id))
    }
}
