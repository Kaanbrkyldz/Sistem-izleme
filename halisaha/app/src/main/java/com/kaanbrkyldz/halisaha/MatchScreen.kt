package com.kaanbrkyldz.halisaha

import androidx.annotation.DrawableRes
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.Checkbox
import androidx.compose.material3.CheckboxDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.DeviceFontFamilyName
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

val ScoreFont = FontFamily(Font(DeviceFontFamilyName("sans-serif-condensed"), weight = FontWeight.Bold))

/** Bir takımın renkleri: panel, üstündeki yazı, sönük yazı. */
class TeamColors(val panel: Color, val ink: Color, val dim: Color)

val Team.colors: TeamColors
    get() = when (this) {
        Team.BLACK -> TeamColors(Palette.Black, Color.White, Palette.OnBlackDim)
        Team.WHITE -> TeamColors(Palette.White, Palette.Black, Palette.OnWhiteDim)
    }

@Composable
fun MatchScreen(state: State, voice: VoiceStatus, actions: AppActions, onOpenSquad: () -> Unit) {
    var confirmFinish by rememberSaveable { mutableStateOf(false) }
    val listening = voice is VoiceStatus.Preparing || voice is VoiceStatus.Listening

    Column(Modifier.fillMaxSize().padding(12.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
        Row(Modifier.weight(1f).fillMaxWidth().clip(RoundedCornerShape(24.dp))) {
            Team.entries.forEach { TeamPanel(it, state, onOpenSquad, actions.onChange, Modifier.weight(1f)) }
        }
        Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(10.dp)) {
            Switch(R.drawable.ic_lock, stringResource(R.string.lock_screen), state.onLockScreen, Modifier.weight(1f), actions.onLockScreen)
            Switch(R.drawable.ic_mic, stringResource(R.string.voice), listening, Modifier.weight(1f), actions.onVoice)
        }
        VoiceLine(state, voice, actions.onChange)
        actions.onAddWidget?.let { addWidget ->
            OutlinedButton(
                addWidget, Modifier.fillMaxWidth().heightIn(min = 52.dp),
                border = BorderStroke(1.5.dp, Palette.OnTurfDim),
            ) {
                Text(stringResource(R.string.add_widget), fontSize = 16.sp)
            }
        }
        Button(
            onClick = { confirmFinish = true },
            enabled = state.goals.isNotEmpty(),
            modifier = Modifier.fillMaxWidth().heightIn(min = 52.dp),
        ) { Text(stringResource(R.string.finish_match), fontSize = 16.sp, fontWeight = FontWeight.Bold) }
    }

    if (confirmFinish) {
        Confirm(
            title = stringResource(R.string.finish_title),
            text = stringResource(R.string.finish_text, state.score(Team.BLACK), state.score(Team.WHITE)),
            action = stringResource(R.string.finish_confirm),
            onDismiss = { confirmFinish = false },
            onConfirm = actions.onFinish,
        )
    }
}

@Composable
private fun Switch(@DrawableRes icon: Int, label: String, on: Boolean, modifier: Modifier, onChange: (Boolean) -> Unit) {
    val ink = if (on) Palette.Black else Color.White
    Row(
        modifier.heightIn(min = 52.dp).clip(RoundedCornerShape(16.dp))
            .background(if (on) Palette.White else Palette.TurfDeep)
            .toggleable(on, role = Role.Switch, onValueChange = onChange)
            .padding(horizontal = 10.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(painterResource(icon), contentDescription = null, tint = ink)
        Text(label, color = ink, fontSize = 15.sp, fontWeight = if (on) FontWeight.Bold else FontWeight.Normal, maxLines = 1)
    }
}

/** Sesli komut açıkken ne deneceğini ve en son ne duyulduğunu gösterir. */
@Composable
private fun VoiceLine(state: State, voice: VoiceStatus, onChange: ((State) -> State) -> Unit) {
    if (voice == VoiceStatus.Off) return
    val example = (voice as? VoiceStatus.Listening)?.example?.let { it.voiceName ?: state.shortName(it) }
    val heard = (voice as? VoiceStatus.Listening)?.lastHeard
    Column(Modifier.fillMaxWidth().padding(horizontal = 4.dp)) {
        Text(
            when {
                voice is VoiceStatus.Preparing -> stringResource(R.string.voice_preparing)
                voice is VoiceStatus.Failed -> stringResource(R.string.voice_failed)
                example == null -> stringResource(R.string.voice_no_squad)
                heard != null -> stringResource(R.string.voice_heard, heard)
                state.voiceNeedsGoal -> stringResource(R.string.voice_hint_goal, example)
                else -> stringResource(R.string.voice_hint, example)
            },
            color = Color.White, fontSize = 15.sp, lineHeight = 20.sp,
        )
        if (voice is VoiceStatus.Listening) {
            Row(
                Modifier.fillMaxWidth().heightIn(min = 48.dp)
                    .toggleable(state.voiceNeedsGoal, role = Role.Checkbox) { on -> onChange { it.copy(voiceNeedsGoal = on) } },
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Checkbox(
                    state.voiceNeedsGoal, onCheckedChange = null, modifier = Modifier.padding(end = 10.dp),
                    colors = CheckboxDefaults.colors(
                        checkedColor = Palette.White, checkmarkColor = Palette.Black, uncheckedColor = Palette.OnTurfDim,
                    ),
                )
                Text(stringResource(R.string.voice_needs_goal), fontSize = 15.sp, color = Color.White)
            }
        }
    }
}

@Composable
private fun TeamPanel(
    team: Team,
    state: State,
    onOpenSquad: () -> Unit,
    onChange: ((State) -> State) -> Unit,
    modifier: Modifier,
) {
    val colors = team.colors
    val black = team == Team.BLACK
    val squad = state.squad(team)
    val unnamed = state.unnamedGoals(team)

    Column(modifier.fillMaxHeight().background(colors.panel).padding(horizontal = 10.dp).padding(top = 14.dp)) {
        Text(
            stringResource(if (black) R.string.black_caps else R.string.white_caps),
            color = colors.ink, fontSize = 16.sp, fontWeight = FontWeight.Bold, letterSpacing = 1.sp,
            textAlign = TextAlign.Center, modifier = Modifier.fillMaxWidth(),
        )
        Text(
            state.score(team).toString(),
            color = colors.ink, fontFamily = ScoreFont, fontWeight = FontWeight.Bold,
            fontSize = 96.sp, lineHeight = 100.sp, maxLines = 1,
            textAlign = TextAlign.Center, modifier = Modifier.fillMaxWidth().testTag("score_$team"),
        )
        Row(Modifier.fillMaxWidth().height(60.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            StepButton(
                if (black) R.drawable.ic_minus_on_black else R.drawable.ic_minus_on_white,
                stringResource(if (black) R.string.black_minus else R.string.white_minus),
                colors.ink.copy(alpha = 0.13f), Modifier.weight(2f),
            ) { onChange { it.removeLastGoal(team) } }
            StepButton(
                if (black) R.drawable.ic_plus_on_white else R.drawable.ic_plus_on_black,
                stringResource(if (black) R.string.black_plus else R.string.white_plus),
                colors.ink, Modifier.weight(3f),
            ) { onChange { it.addGoal(team, System.currentTimeMillis()) } }
        }
        if (squad.isEmpty()) {
            Box(
                Modifier.weight(1f).fillMaxWidth().padding(vertical = 10.dp)
                    .clip(RoundedCornerShape(12.dp)).clickable(onClick = onOpenSquad),
                Alignment.Center,
            ) {
                Text(
                    stringResource(R.string.add_players), color = colors.dim, fontSize = 16.sp,
                    textAlign = TextAlign.Center, modifier = Modifier.padding(8.dp),
                )
            }
        } else {
            LazyColumn(Modifier.weight(1f).padding(top = 8.dp), contentPadding = PaddingValues(bottom = 10.dp)) {
                items(squad, key = { it.id }) { player ->
                    PlayerRow(player.name, state.goalsOf(player.id), colors) {
                        onChange { it.addPlayerGoal(player.id, System.currentTimeMillis()) }
                    }
                }
                if (unnamed > 0) item {
                    Text(
                        stringResource(R.string.unnamed_goals, unnamed), color = colors.dim, fontSize = 14.sp,
                        modifier = Modifier.padding(horizontal = 6.dp, vertical = 10.dp),
                    )
                }
            }
        }
    }
}

@Composable
private fun StepButton(@DrawableRes icon: Int, label: String, fill: Color, modifier: Modifier, onClick: () -> Unit) {
    Box(
        modifier.fillMaxHeight().clip(RoundedCornerShape(16.dp)).background(fill)
            .clickable(role = Role.Button, onClick = onClick)
            .semantics { contentDescription = label },
        Alignment.Center,
    ) { Icon(painterResource(icon), contentDescription = null, tint = Color.Unspecified) }
}

@Composable
private fun PlayerRow(name: String, goals: Int, colors: TeamColors, onClick: () -> Unit) {
    val label = stringResource(R.string.player_goal_action, name, goals)
    Row(
        Modifier.fillMaxWidth().heightIn(min = 50.dp).clip(RoundedCornerShape(12.dp))
            .clickable(role = Role.Button, onClick = onClick)
            .semantics(mergeDescendants = true) { contentDescription = label }
            .padding(horizontal = 6.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(6.dp),
    ) {
        Text(
            name, color = if (goals > 0) colors.ink else colors.dim, fontSize = 18.sp,
            fontWeight = if (goals > 0) FontWeight.Bold else FontWeight.Normal,
            maxLines = 1, overflow = TextOverflow.Ellipsis, modifier = Modifier.weight(1f),
        )
        if (goals > 0) {
            Box(
                Modifier.height(28.dp).widthIn(min = 28.dp).clip(RoundedCornerShape(14.dp))
                    .background(colors.ink).padding(horizontal = 7.dp),
                Alignment.Center,
            ) { Text(goals.toString(), color = colors.panel, fontSize = 16.sp, fontWeight = FontWeight.Bold) }
        }
    }
}

@Composable
fun Confirm(title: String, text: String, action: String, onDismiss: () -> Unit, onConfirm: () -> Unit) {
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(title) },
        text = { Text(text, fontSize = 16.sp) },
        confirmButton = { Button({ onConfirm(); onDismiss() }) { Text(action) } },
        dismissButton = { TextButton(onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}

@Composable
fun Notice(text: String, onDismiss: () -> Unit) {
    AlertDialog(
        onDismissRequest = onDismiss,
        text = { Text(text, fontSize = 16.sp) },
        confirmButton = { Button(onDismiss) { Text(stringResource(R.string.ok)) } },
    )
}
