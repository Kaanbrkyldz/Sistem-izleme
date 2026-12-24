package com.kaanbrkyldz.halisaha

import android.appwidget.AppWidgetManager
import android.content.ComponentName
import android.content.Context
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.consumeWindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource

class MainActivity : ComponentActivity() {
    private var hasWidget by mutableStateOf(true)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val bars = SystemBarStyle.dark(android.graphics.Color.TRANSPARENT)
        enableEdgeToEdge(bars, bars)
        setContent {
            val state by Store.state(this).collectAsState()
            App(
                state = state,
                showAddWidget = !hasWidget,
                onAddWidget = { requestWidget(this) },
                onChange = { Store.update(this, it) },
            )
        }
    }

    override fun onResume() {
        super.onResume()
        val canPin = AppWidgetManager.getInstance(this).isRequestPinAppWidgetSupported
        hasWidget = !canPin || ScoreWidget.ids(this).isNotEmpty()
    }

    private fun requestWidget(context: Context) {
        AppWidgetManager.getInstance(context)
            .requestPinAppWidget(ComponentName(context, ScoreWidget::class.java), null, null)
    }
}

object Palette {
    val Turf = Color(0xFF1E6B3C)
    val TurfDeep = Color(0xFF154D2B)
    val Black = Color(0xFF141617)
    val White = Color(0xFFF5F4EF)
    val OnBlackDim = Color(0xFFB4B9BB)
    val OnWhiteDim = Color(0xFF5A6063)
    val OnTurfDim = Color(0xFFD3E5D9)
}

private enum class Tab(@param:StringRes val label: Int, @param:DrawableRes val icon: Int) {
    MATCH(R.string.tab_match, R.drawable.ic_match),
    SQUAD(R.string.tab_squad, R.drawable.ic_squad),
    HISTORY(R.string.tab_history, R.drawable.ic_history),
}

@Composable
fun App(state: State, showAddWidget: Boolean, onAddWidget: () -> Unit, onChange: ((State) -> State) -> Unit) {
    var tab by rememberSaveable { mutableStateOf(Tab.MATCH) }
    BackHandler(tab != Tab.MATCH) { tab = Tab.MATCH }
    MaterialTheme(
        colorScheme = darkColorScheme(
            primary = Palette.White,
            onPrimary = Palette.Black,
            background = Palette.Turf,
            onBackground = Color.White,
            surface = Palette.Turf,
            onSurface = Color.White,
            onSurfaceVariant = Palette.OnTurfDim,
            surfaceContainerHigh = Palette.TurfDeep,
            outline = Palette.OnTurfDim,
        )
    ) {
        Scaffold(
            containerColor = Palette.Turf,
            bottomBar = {
                NavigationBar(containerColor = Palette.TurfDeep) {
                    Tab.entries.forEach {
                        NavigationBarItem(
                            selected = tab == it,
                            onClick = { tab = it },
                            icon = { Icon(painterResource(it.icon), contentDescription = null) },
                            label = { Text(stringResource(it.label)) },
                            colors = NavigationBarItemDefaults.colors(
                                selectedIconColor = Palette.Black,
                                selectedTextColor = Color.White,
                                indicatorColor = Palette.White,
                                unselectedIconColor = Palette.OnTurfDim,
                                unselectedTextColor = Palette.OnTurfDim,
                            ),
                        )
                    }
                }
            },
        ) { padding ->
            // consume: klavye açılınca alt çubuğun payı ikinci kez eklenmesin
            Box(Modifier.fillMaxSize().padding(padding).consumeWindowInsets(padding)) {
                when (tab) {
                    Tab.MATCH -> MatchScreen(state, showAddWidget, onAddWidget, { tab = Tab.SQUAD }, onChange)
                    Tab.SQUAD -> SquadScreen(state, onChange)
                    Tab.HISTORY -> HistoryScreen(state, onChange)
                }
            }
        }
    }
}
