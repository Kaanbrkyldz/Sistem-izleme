package com.kaanbrkyldz.halisaha

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.view.View
import android.widget.RemoteViews
import androidx.core.app.NotificationCompat

/** Kilit ekranında duran skor. Düğmeleri telefonun kilidini açmadan çalışır. */
object MatchNotification {
    const val ID = 1
    private const val CHANNEL = "mac"
    private const val MAX_ROWS = 6 // bildirimin izin verilen en büyük boyu buna yeter

    private val CELLS = intArrayOf(R.id.black_left, R.id.black_right, R.id.white_left, R.id.white_right)

    fun refresh(context: Context) {
        val manager = context.getSystemService(NotificationManager::class.java)
        val state = Store.state(context).value
        val listening = VoiceService.isActive
        if (state.onLockScreen || listening) manager.notify(ID, build(context, state, listening)) else manager.cancel(ID)
    }

    fun build(context: Context, state: State, listening: Boolean): Notification {
        // Sessiz ama "önemli": düşük önemli bildirimler birçok telefonda kilit ekranında gizlenir.
        val channel = NotificationChannel(
            CHANNEL, context.getString(R.string.channel_match), NotificationManager.IMPORTANCE_DEFAULT,
        ).apply {
            setSound(null, null)
            enableVibration(false)
            setShowBadge(false)
            lockscreenVisibility = Notification.VISIBILITY_PUBLIC
        }
        context.getSystemService(NotificationManager::class.java).createNotificationChannel(channel)

        val openApp = PendingIntent.getActivity(
            context, 0, Intent(context, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE,
        )
        return NotificationCompat.Builder(context, CHANNEL)
            .setSmallIcon(R.drawable.ic_match)
            .setColor(context.getColor(R.color.turf))
            .setContentTitle(context.getString(R.string.score_line, state.score(Team.BLACK), state.score(Team.WHITE)))
            .setSubText(if (listening) context.getString(R.string.listening) else null)
            .setStyle(NotificationCompat.DecoratedCustomViewStyle())
            .setCustomContentView(scoreRow(context, state))
            .setCustomBigContentView(full(context, state))
            .setContentIntent(openApp)
            .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
            .setForegroundServiceBehavior(NotificationCompat.FOREGROUND_SERVICE_IMMEDIATE)
            .setOngoing(true)
            .setOnlyAlertOnce(true)
            .setShowWhen(false)
            .build()
    }

    private fun scoreRow(context: Context, state: State) =
        RemoteViews(context.packageName, R.layout.notification_score).apply {
            setTextViewText(R.id.black_score, state.score(Team.BLACK).toString())
            setTextViewText(R.id.white_score, state.score(Team.WHITE).toString())
            setOnClickPendingIntent(R.id.black_plus, ScoreWidget.teamAction(context, ScoreWidget.ACTION_PLUS, Team.BLACK))
            setOnClickPendingIntent(R.id.black_minus, ScoreWidget.teamAction(context, ScoreWidget.ACTION_MINUS, Team.BLACK))
            setOnClickPendingIntent(R.id.white_plus, ScoreWidget.teamAction(context, ScoreWidget.ACTION_PLUS, Team.WHITE))
            setOnClickPendingIntent(R.id.white_minus, ScoreWidget.teamAction(context, ScoreWidget.ACTION_MINUS, Team.WHITE))
        }

    /** Skorun altında isimler: solda iki sütun siyah, sağda iki sütun beyaz takım. */
    private fun full(context: Context, state: State): RemoteViews {
        val views = RemoteViews(context.packageName, R.layout.notification_full)
        views.addView(R.id.rows, scoreRow(context, state))
        val black = state.squad(Team.BLACK).chunked(2)
        val white = state.squad(Team.WHITE).chunked(2)
        val rows = maxOf(black.size, white.size).coerceAtMost(MAX_ROWS)
        val layout = if (rows <= 4) R.layout.notification_names else R.layout.notification_names_small
        for (i in 0 until rows) {
            val row = RemoteViews(context.packageName, layout)
            val players = listOf(black, white).flatMap { side ->
                val pair = side.getOrNull(i).orEmpty()
                listOf(pair.getOrNull(0), pair.getOrNull(1))
            }
            CELLS.forEachIndexed { cell, id -> name(context, row, id, players[cell], state) }
            views.addView(R.id.rows, row)
        }
        return views
    }

    private fun name(context: Context, row: RemoteViews, cell: Int, player: Player?, state: State) {
        if (player == null) {
            row.setViewVisibility(cell, View.INVISIBLE)
            return
        }
        val goals = state.goalsOf(player.id)
        val short = state.shortName(player)
        // Sayı başta: uzun isim kısalınca gol sayısı kaybolmasın.
        row.setTextViewText(cell, if (goals > 0) ScoreWidget.bold("$goals  $short") else short)
        row.setContentDescription(cell, context.getString(R.string.player_goal_action, player.name, goals))
        row.setOnClickPendingIntent(cell, ScoreWidget.playerAction(context, player.id))
    }
}
