package com.kaanbrkyldz.halisaha

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

@Composable
fun SquadScreen(state: State, actions: AppActions) {
    val onChange = actions.onChange
    val context = LocalContext.current
    val vocabulary by produceState<Vocabulary?>(null) {
        value = withContext(Dispatchers.IO) { VoiceModel.vocabulary(context) }
    }
    var toEdit by remember { mutableStateOf<Player?>(null) }
    var name by rememberSaveable { mutableStateOf("") }
    var toDelete by remember { mutableStateOf<Player?>(null) }
    val exists = state.hasPlayer(name)
    val list = rememberLazyListState()
    var added by remember { mutableStateOf(false) }

    // Yeni oyuncu listenin sonuna eklenir; klavye açıkken de görünsün.
    LaunchedEffect(state.players.size) {
        if (added) list.animateScrollToItem(state.players.lastIndex)
        added = false
    }

    fun add(team: Team) {
        val entered = name
        onChange { it.addPlayer(entered, team) }
        name = ""
        added = true
    }

    Column(Modifier.fillMaxSize().imePadding().padding(horizontal = 16.dp).padding(top = 12.dp)) {
        OutlinedTextField(
            value = name,
            onValueChange = { name = it.take(24) },
            label = { Text(stringResource(R.string.player_name)) },
            isError = exists,
            supportingText = if (exists) {
                { Text(stringResource(R.string.player_exists)) }
            } else null,
            singleLine = true,
            keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Words),
            colors = OutlinedTextFieldDefaults.colors(
                errorLabelColor = Color.White, errorBorderColor = Color.White,
                errorSupportingTextColor = Color.White, errorCursorColor = Color.White,
            ),
            modifier = Modifier.fillMaxWidth(),
        )
        Row(Modifier.fillMaxWidth().padding(top = 10.dp), Arrangement.spacedBy(10.dp)) {
            Team.entries.forEach { team ->
                Button(
                    onClick = { add(team) },
                    enabled = name.isNotBlank() && !exists,
                    shape = RoundedCornerShape(14.dp),
                    colors = ButtonDefaults.buttonColors(
                        containerColor = team.colors.panel, contentColor = team.colors.ink,
                        disabledContainerColor = team.colors.panel.copy(alpha = 0.45f),
                        disabledContentColor = team.colors.ink.copy(alpha = 0.7f),
                    ),
                    modifier = Modifier.weight(1f).heightIn(min = 50.dp),
                ) {
                    Text(
                        stringResource(if (team == Team.BLACK) R.string.add_to_black else R.string.add_to_white),
                        fontSize = 16.sp,
                    )
                }
            }
        }

        OutlinedButton(
            actions.onPickLineup, Modifier.fillMaxWidth().padding(top = 10.dp).heightIn(min = 50.dp),
            shape = RoundedCornerShape(14.dp), border = BorderStroke(1.5.dp, Palette.OnTurfDim),
        ) {
            Icon(painterResource(R.drawable.ic_image), contentDescription = null, Modifier.padding(end = 8.dp))
            Text(stringResource(R.string.import_button), fontSize = 16.sp)
        }

        if (state.players.isEmpty()) {
            Text(
                stringResource(R.string.squad_empty), color = Palette.OnTurfDim, fontSize = 16.sp,
                lineHeight = 23.sp, modifier = Modifier.padding(top = 24.dp),
            )
        } else {
            Text(
                stringResource(R.string.squad_counts, state.squad(Team.BLACK).size, state.squad(Team.WHITE).size),
                fontSize = 16.sp, fontWeight = FontWeight.Bold, modifier = Modifier.padding(top = 20.dp, bottom = 6.dp),
            )
            LazyColumn(state = list, contentPadding = PaddingValues(bottom = 16.dp)) {
                items(state.players, key = { it.id }) { player ->
                    SquadRow(
                        player,
                        spoken = vocabulary?.let { VoiceRules.callNames(player, state.players, it).isNotEmpty() } ?: true,
                        onEdit = { toEdit = player },
                        onTeam = { team -> onChange { it.setTeam(player.id, team) } },
                        onDelete = {
                            if (state.goalsOf(player.id) > 0) toDelete = player
                            else onChange { it.removePlayer(player.id) }
                        },
                    )
                    HorizontalDivider(color = Color.White.copy(alpha = 0.18f))
                }
            }
        }
    }

    toEdit?.let { player -> EditPlayer(player, state, vocabulary, onChange) { toEdit = null } }

    toDelete?.let { player ->
        Confirm(
            title = stringResource(R.string.delete_player_title, player.name),
            text = stringResource(R.string.delete_player_text, state.goalsOf(player.id)),
            action = stringResource(R.string.delete),
            onDismiss = { toDelete = null },
            onConfirm = { onChange { it.removePlayer(player.id) } },
        )
    }
}

@Composable
private fun SquadRow(player: Player, spoken: Boolean, onEdit: () -> Unit, onTeam: (Team?) -> Unit, onDelete: () -> Unit) {
    Row(Modifier.fillMaxWidth().padding(vertical = 6.dp), verticalAlignment = Alignment.CenterVertically) {
        val editLabel = stringResource(R.string.edit_player, player.name)
        Column(
            Modifier.weight(1f).padding(end = 6.dp).heightIn(min = 48.dp).clip(RoundedCornerShape(10.dp))
                .clickable(onClickLabel = editLabel, onClick = onEdit),
            verticalArrangement = Arrangement.Center,
        ) {
            Text(
                player.name, color = if (player.team == null) Palette.OnTurfDim else Color.White, fontSize = 17.sp,
                maxLines = 1, overflow = TextOverflow.Ellipsis,
            )
            if (!spoken && player.team != null) {
                Text(stringResource(R.string.voice_unknown_short), color = Palette.OnTurfDim, fontSize = 13.sp, maxLines = 1)
            }
        }
        Row(Modifier.clip(RoundedCornerShape(12.dp)).background(Palette.TurfDeep)) {
            Choice(R.string.black, player.team == Team.BLACK, Team.BLACK.colors.panel, Team.BLACK.colors.ink) { onTeam(Team.BLACK) }
            Choice(R.string.white, player.team == Team.WHITE, Team.WHITE.colors.panel, Team.WHITE.colors.ink) { onTeam(Team.WHITE) }
            Choice(R.string.none, player.team == null, Palette.OnTurfDim, Palette.Black) { onTeam(null) }
        }
        IconButton(onDelete) {
            Icon(
                painterResource(R.drawable.ic_close), stringResource(R.string.delete_player, player.name),
                Modifier.size(20.dp), tint = Palette.OnTurfDim,
            )
        }
    }
}

/** İsim ve sesle söylenen ad. Ses modeli her adı bilmez; yazarken tanınıp tanınmadığı görünür. */
@Composable
private fun EditPlayer(
    player: Player, state: State, vocabulary: Vocabulary?, onChange: ((State) -> State) -> Unit, onDismiss: () -> Unit,
) {
    var name by remember { mutableStateOf(player.name) }
    var voiceName by remember { mutableStateOf(player.voiceName.orEmpty()) }
    val exists = state.players.any { it.id != player.id && it.name.equals(name.trim(), ignoreCase = true) }
    val edited = player.copy(name = name.trim(), voiceName = voiceName.trim().ifEmpty { null })
    val spoken = vocabulary?.let { VoiceRules.callNames(edited, state.players, it).firstOrNull() }

    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.edit_title)) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                OutlinedTextField(
                    name, { name = it.take(24) }, label = { Text(stringResource(R.string.player_name)) },
                    singleLine = true, isError = exists,
                    supportingText = if (exists) {
                        { Text(stringResource(R.string.player_exists)) }
                    } else null,
                    keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Words),
                )
                if (vocabulary != null && name.isNotBlank()) {
                    Text(
                        if (spoken != null) {
                            stringResource(R.string.voice_known, spoken.replace("i\u0307", "i"))
                        } else stringResource(R.string.voice_unknown),
                        color = Color.White, fontSize = 15.sp, lineHeight = 21.sp,
                    )
                }
                OutlinedTextField(
                    voiceName, { voiceName = it.take(24) }, label = { Text(stringResource(R.string.voice_name)) },
                    singleLine = true,
                )
            }
        },
        confirmButton = {
            Button(
                { onChange { it.editPlayer(player.id, name, voiceName) }; onDismiss() },
                enabled = name.isNotBlank() && !exists,
            ) { Text(stringResource(R.string.save)) }
        },
        dismissButton = { TextButton(onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}

@Composable
private fun Choice(label: Int, selected: Boolean, fill: Color, ink: Color, onClick: () -> Unit) {
    Box(
        Modifier.selectable(selected, role = Role.RadioButton, onClick = onClick)
            .background(if (selected) fill else Color.Transparent, RoundedCornerShape(12.dp))
            .heightIn(min = 48.dp).padding(horizontal = 11.dp),
        Alignment.Center,
    ) {
        Text(
            stringResource(label), color = if (selected) ink else Palette.OnTurfDim, fontSize = 14.sp,
            fontWeight = if (selected) FontWeight.Bold else FontWeight.Normal, maxLines = 1,
        )
    }
}
