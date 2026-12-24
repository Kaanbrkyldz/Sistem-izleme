package com.kaanbrkyldz.halisaha

import androidx.compose.foundation.background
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
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

@Composable
fun SquadScreen(state: State, onChange: ((State) -> State) -> Unit) {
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
private fun SquadRow(player: Player, onTeam: (Team?) -> Unit, onDelete: () -> Unit) {
    Row(Modifier.fillMaxWidth().padding(vertical = 6.dp), verticalAlignment = Alignment.CenterVertically) {
        Text(
            player.name, color = if (player.team == null) Palette.OnTurfDim else Color.White, fontSize = 18.sp,
            maxLines = 1, overflow = TextOverflow.Ellipsis, modifier = Modifier.weight(1f).padding(end = 8.dp),
        )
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
