package com.kaanbrkyldz.halisaha

import android.Manifest
import android.appwidget.AppWidgetManager
import android.content.ComponentName
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.util.Log
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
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
import androidx.core.content.IntentCompat
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

class MainActivity : ComponentActivity() {
    private var hasWidget by mutableStateOf(true)
    private var lineup by mutableStateOf<LineupImport?>(null)
    private var permissionDenied by mutableStateOf(false)
    private var afterPermission: (() -> Unit)? = null

    private val askPermission = registerForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { result ->
        if (result.values.all { it }) afterPermission?.invoke() else permissionDenied = true
        afterPermission = null
    }
    private val pickImage = registerForActivityResult(ActivityResultContracts.PickVisualMedia()) { it?.let(::readLineup) }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val bars = SystemBarStyle.dark(android.graphics.Color.TRANSPARENT)
        enableEdgeToEdge(bars, bars)
        if (savedInstanceState == null) openShared(intent)
        setContent {
            val state by Store.state(this).collectAsState()
            val voice by VoiceService.status.collectAsState()
            App(
                state = state,
                voice = voice,
                lineup = lineup,
                permissionDenied = permissionDenied,
                actions = AppActions(
                    onChange = { Store.update(this, it) },
                    onAddWidget = if (hasWidget) null else ::requestWidget,
                    onLockScreen = ::showOnLockScreen,
                    onVoice = ::listen,
                    onFinish = {
                        VoiceService.stop(this)
                        Store.update(this) { it.finishMatch(System.currentTimeMillis()) }
                    },
                    onPickLineup = { pickImage.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly)) },
                    onLineup = { lineup = it },
                    onPermissionSeen = { permissionDenied = false },
                ),
            )
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        openShared(intent)
    }

    override fun onResume() {
        super.onResume()
        val canPin = AppWidgetManager.getInstance(this).isRequestPinAppWidgetSupported
        hasWidget = !canPin || ScoreWidget.ids(this).isNotEmpty()
    }

    private fun requestWidget() {
        AppWidgetManager.getInstance(this).requestPinAppWidget(ComponentName(this, ScoreWidget::class.java), null, null)
    }

    private fun showOnLockScreen(show: Boolean) {
        if (!show) {
            VoiceService.stop(this) // dinlerken bildirim zorunlu; biri kapanınca ikisi de kapanır
            Store.update(this) { it.copy(onLockScreen = false) }
        } else withPermissions(notifications()) {
            Store.update(this) { it.copy(onLockScreen = true) }
        }
    }

    private fun listen(on: Boolean) {
        if (!on) VoiceService.stop(this)
        else withPermissions(notifications() + Manifest.permission.RECORD_AUDIO) {
            Store.update(this) { it.copy(onLockScreen = true) }
            VoiceService.start(this)
        }
    }

    private fun notifications() =
        if (Build.VERSION.SDK_INT >= 33) listOf(Manifest.permission.POST_NOTIFICATIONS) else emptyList()

    private fun withPermissions(permissions: List<String>, action: () -> Unit) {
        val missing = permissions.filter { checkSelfPermission(it) != PackageManager.PERMISSION_GRANTED }
        if (missing.isEmpty()) return action()
        afterPermission = action
        askPermission.launch(missing.toTypedArray())
    }

    private fun openShared(intent: Intent) {
        if (intent.action != Intent.ACTION_SEND) return
        IntentCompat.getParcelableExtra(intent, Intent.EXTRA_STREAM, Uri::class.java)?.let(::readLineup)
    }

    private fun readLineup(image: Uri) {
        lineup = LineupImport.Reading
        lifecycleScope.launch {
            val seen = withContext(Dispatchers.IO) {
                runCatching { LineupImage.read(this@MainActivity, image) }
                    .onFailure { Log.w("MainActivity", "Kadro okunamadı", it) }
                    .getOrDefault(emptyList())
            }
            lineup = if (seen.isEmpty()) LineupImport.Failed else LineupImport.Ready(seen)
        }
    }
}

/** Ekrandan yapılabilenler. [onAddWidget] widget zaten varsa null. */
class AppActions(
    val onChange: ((State) -> State) -> Unit = {},
    val onAddWidget: (() -> Unit)? = null,
    val onLockScreen: (Boolean) -> Unit = {},
    val onVoice: (Boolean) -> Unit = {},
    val onFinish: () -> Unit = {},
    val onPickLineup: () -> Unit = {},
    val onLineup: (LineupImport?) -> Unit = {},
    val onPermissionSeen: () -> Unit = {},
)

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
fun App(state: State, voice: VoiceStatus, lineup: LineupImport?, permissionDenied: Boolean, actions: AppActions) {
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
                    Tab.MATCH -> MatchScreen(state, voice, actions) { tab = Tab.SQUAD }
                    Tab.SQUAD -> SquadScreen(state, actions)
                    Tab.HISTORY -> HistoryScreen(state, actions.onChange)
                }
            }
        }
        lineup?.let { LineupDialog(state, it, actions) { tab = Tab.SQUAD } }
        if (permissionDenied) Notice(stringResource(R.string.permission_denied), actions.onPermissionSeen)
    }
}
