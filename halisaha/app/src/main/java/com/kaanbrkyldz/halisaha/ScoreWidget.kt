package com.kaanbrkyldz.halisaha

import android.app.PendingIntent
import android.appwidget.AppWidgetManager
import android.appwidget.AppWidgetProvider
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.graphics.Typeface
import android.os.Build
import android.text.SpannableString
import android.text.Spanned
import android.text.style.StyleSpan
import android.view.View
import android.widget.RemoteViews
import androidx.core.widget.RemoteViewsCompat

class ScoreWidget : AppWidgetProvider() {

    override fun onUpdate(context: Context, manager: AppWidgetManager, ids: IntArray) {
        val state = Store.state(context).value
        ids.forEach { manager.updateAppWidget(it, build(context, it, state)) }
        MatchNotification.refresh(context) // telefon yeniden başlayınca bildirim de geri gelsin
    }

    override fun onReceive(context: Context, intent: Intent) {
        val now = System.currentTimeMillis()
        val team = intent.getStringExtra(EXTRA_TEAM)?.let(Team::valueOf)
        when (intent.action) {
            ACTION_PLUS -> if (team != null) Store.update(context) { it.addGoal(team, now) }
            ACTION_MINUS -> if (team != null) Store.update(context) { it.removeLastGoal(team) }
            ACTION_PLAYER -> Store.update(context) { it.addPlayerGoal(intent.getIntExtra(EXTRA_PLAYER, 0), now) }
            else -> super.onReceive(context, intent)
        }
    }

    /** Bir takımın widget'taki parçaları. */
    private class Half(
        val team: Team, val header: Int, val score: Int, val plus: Int, val minus: Int,
        val list: Int, val empty: Int, val row: Int, val ink: Int, val dimInk: Int,
    )

    companion object {
        const val ACTION_PLUS = "com.kaanbrkyldz.halisaha.PLUS"
        const val ACTION_MINUS = "com.kaanbrkyldz.halisaha.MINUS"
        const val ACTION_PLAYER = "com.kaanbrkyldz.halisaha.PLAYER"
        const val EXTRA_TEAM = "team"
        const val EXTRA_PLAYER = "player"

        private val HALVES = listOf(
            Half(
                Team.BLACK, R.id.black_header, R.id.black_score, R.id.black_plus, R.id.black_minus,
                R.id.black_list, R.id.black_empty, R.layout.widget_row_black, R.color.on_black, R.color.on_black_dim,
            ),
            Half(
                Team.WHITE, R.id.white_header, R.id.white_score, R.id.white_plus, R.id.white_minus,
                R.id.white_list, R.id.white_empty, R.layout.widget_row_white, R.color.on_white, R.color.on_white_dim,
            ),
        )

        fun ids(context: Context): IntArray =
            AppWidgetManager.getInstance(context).getAppWidgetIds(ComponentName(context, ScoreWidget::class.java))

        fun refresh(context: Context) {
            val manager = AppWidgetManager.getInstance(context)
            val state = Store.state(context).value
            ids(context).forEach { manager.updateAppWidget(it, build(context, it, state)) }
        }

        fun build(context: Context, widgetId: Int, state: State): RemoteViews {
            val views = RemoteViews(context.packageName, R.layout.widget)
            val openApp = PendingIntent.getActivity(
                context, 0, Intent(context, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE,
            )
            for (half in HALVES) {
                views.setTextViewText(half.score, state.score(half.team).toString())
                views.setOnClickPendingIntent(half.plus, teamAction(context, ACTION_PLUS, half.team))
                views.setOnClickPendingIntent(half.minus, teamAction(context, ACTION_MINUS, half.team))
                views.setOnClickPendingIntent(half.header, openApp)
                views.setOnClickPendingIntent(half.empty, openApp)

                val squad = state.squad(half.team)
                val items = RemoteViewsCompat.RemoteCollectionItems.Builder()
                    .setHasStableIds(true)
                    .setViewTypeCount(1)
                squad.forEach { items.addItem(it.id.toLong(), row(context, half, it, state.goalsOf(it.id))) }
                RemoteViewsCompat.setRemoteAdapter(context, views, widgetId, half.list, items.build())
                views.setViewVisibility(half.empty, if (squad.isEmpty()) View.VISIBLE else View.GONE)
                views.setPendingIntentTemplate(half.list, playerTemplate(context))
            }
            return views
        }

        private fun row(context: Context, half: Half, player: Player, goals: Int) =
            RemoteViews(context.packageName, half.row).apply {
                setTextViewText(R.id.name, if (goals > 0) bold(player.name) else player.name)
                setTextColor(R.id.name, context.getColor(if (goals > 0) half.ink else half.dimInk))
                setTextViewText(R.id.goals, goals.toString())
                setViewVisibility(R.id.goals, if (goals > 0) View.VISIBLE else View.INVISIBLE)
                setContentDescription(R.id.row, context.getString(R.string.player_goal_action, player.name, goals))
                setOnClickFillInIntent(R.id.row, Intent().putExtra(EXTRA_PLAYER, player.id))
            }

        fun bold(text: String) = SpannableString(text).apply {
            setSpan(StyleSpan(Typeface.BOLD), 0, length, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
        }

        private fun action(context: Context, name: String) = Intent(context, ScoreWidget::class.java)
            .setAction(name)
            .addFlags(Intent.FLAG_RECEIVER_FOREGROUND) // basış sıraya girmeden hemen işlensin

        fun teamAction(context: Context, name: String, team: Team): PendingIntent =
            PendingIntent.getBroadcast(
                context, team.ordinal, action(context, name).putExtra(EXTRA_TEAM, team.name),
                PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE,
            )

        fun playerAction(context: Context, playerId: Int): PendingIntent = PendingIntent.getBroadcast(
            context, playerId, action(context, ACTION_PLAYER).putExtra(EXTRA_PLAYER, playerId),
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE,
        )

        // Listede her satır kendi oyuncusunu bu şablona eklediği için değiştirilebilir olmak zorunda.
        private fun playerTemplate(context: Context): PendingIntent {
            val mutable = if (Build.VERSION.SDK_INT >= 31) PendingIntent.FLAG_MUTABLE else 0
            return PendingIntent.getBroadcast(
                context, 0, action(context, ACTION_PLAYER), PendingIntent.FLAG_UPDATE_CURRENT or mutable,
            )
        }
    }
}
