package com.kaanbrkyldz.halisaha

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.IntrinsicSize
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/** Ekran görüntüsünden kadro kurmanın aşamaları. */
sealed interface LineupImport {
    data object Reading : LineupImport
    data object Failed : LineupImport
    data class Ready(val seen: List<Seen>) : LineupImport
}

@Composable
fun LineupDialog(state: State, lineup: LineupImport, actions: AppActions, onApplied: () -> Unit) {
    val close = { actions.onLineup(null) }
    when (lineup) {
        LineupImport.Reading -> AlertDialog(
            onDismissRequest = {},
            confirmButton = {},
            text = {
                Row(Modifier.padding(8.dp), Arrangement.spacedBy(16.dp), Alignment.CenterVertically) {
                    CircularProgressIndicator()
                    Text(stringResource(R.string.import_reading), fontSize = 16.sp)
                }
            },
        )
        LineupImport.Failed -> Notice(stringResource(R.string.import_failed), close)
        is LineupImport.Ready -> AlertDialog(
            onDismissRequest = close,
            title = { Text(stringResource(R.string.import_title)) },
            text = {
                val known = state.matchLineup(lineup.seen)
                Column(Modifier.verticalScroll(rememberScrollState())) {
                    Row(Modifier.fillMaxWidth().height(IntrinsicSize.Min).clip(RoundedCornerShape(16.dp))) {
                        Team.entries.forEach { team ->
                            Side(team, lineup.seen.filter { it.team == team }, known, Modifier.weight(1f)) { moved ->
                                val other = if (team == Team.BLACK) Team.WHITE else Team.BLACK
                                actions.onLineup(LineupImport.Ready(lineup.seen.map { if (it === moved) it.copy(team = other) else it }))
                            }
                        }
                    }
                    Text(
                        stringResource(R.string.import_help), fontSize = 14.sp, lineHeight = 20.sp,
                        modifier = Modifier.padding(top = 12.dp),
                    )
                }
            },
            confirmButton = {
                Button({ actions.onChange { it.applyLineup(lineup.seen) }; close(); onApplied() }) {
                    Text(stringResource(R.string.import_apply))
                }
            },
            dismissButton = { TextButton(close) { Text(stringResource(R.string.cancel)) } },
        )
    }
}

@Composable
private fun Side(team: Team, seen: List<Seen>, known: Map<Seen, Player?>, modifier: Modifier, onMove: (Seen) -> Unit) {
    val colors = team.colors
    Column(modifier.fillMaxHeight().background(colors.panel).padding(vertical = 10.dp)) {
        Text(
            stringResource(if (team == Team.BLACK) R.string.black_caps else R.string.white_caps) + "  ${seen.size}",
            color = colors.ink, fontSize = 14.sp, fontWeight = FontWeight.Bold, modifier = Modifier.padding(horizontal = 10.dp),
        )
        seen.forEach { s ->
            val player = known[s]
            Column(
                Modifier.fillMaxWidth().heightIn(min = 48.dp).clickable { onMove(s) }.padding(horizontal = 10.dp),
                verticalArrangement = Arrangement.Center,
            ) {
                Text(player?.name ?: s.name, color = colors.ink, fontSize = 16.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
                if (player == null) Text(stringResource(R.string.import_new), color = colors.dim, fontSize = 13.sp)
            }
        }
    }
}
