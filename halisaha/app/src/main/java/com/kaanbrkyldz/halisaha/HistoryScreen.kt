package com.kaanbrkyldz.halisaha

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.IntrinsicSize
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

@Composable
fun HistoryScreen(state: State, onChange: ((State) -> State) -> Unit) {
    var toDelete by remember { mutableStateOf<PastMatch?>(null) }
    val dateFormat = remember { SimpleDateFormat("d MMMM yyyy EEEE, HH:mm", Locale.forLanguageTag("tr-TR")) }

    if (state.history.isEmpty()) {
        Text(
            stringResource(R.string.history_empty), color = Palette.OnTurfDim, fontSize = 16.sp,
            lineHeight = 23.sp, modifier = Modifier.padding(16.dp).padding(top = 12.dp),
        )
    }
    LazyColumn(
        Modifier.fillMaxSize(), contentPadding = PaddingValues(12.dp),
        verticalArrangement = Arrangement.spacedBy(16.dp),
    ) {
        items(state.history) { match ->
            Column {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Text(
                        dateFormat.format(Date(match.endedAt)), fontSize = 15.sp,
                        modifier = Modifier.weight(1f).padding(start = 6.dp),
                    )
                    IconButton({ toDelete = match }) {
                        Icon(
                            painterResource(R.drawable.ic_close), stringResource(R.string.delete_match),
                            Modifier.size(20.dp), tint = Palette.OnTurfDim,
                        )
                    }
                }
                Row(Modifier.fillMaxWidth().height(IntrinsicSize.Min).clip(RoundedCornerShape(18.dp))) {
                    PastPanel(Team.BLACK, match.black, Modifier.weight(1f))
                    PastPanel(Team.WHITE, match.white, Modifier.weight(1f))
                }
            }
        }
    }

    toDelete?.let { match ->
        Confirm(
            title = stringResource(R.string.delete_match_title),
            text = stringResource(R.string.delete_match_text),
            action = stringResource(R.string.delete),
            onDismiss = { toDelete = null },
            onConfirm = { onChange { it.deletePast(match) } },
        )
    }
}

@Composable
private fun PastPanel(team: Team, side: PastSide, modifier: Modifier) {
    val colors = team.colors
    val unnamed = side.score - side.scorers.sumOf { it.goals }
    Column(modifier.fillMaxHeight().background(colors.panel).padding(14.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(
                stringResource(if (team == Team.BLACK) R.string.black_caps else R.string.white_caps),
                color = colors.ink, fontSize = 14.sp, fontWeight = FontWeight.Bold, letterSpacing = 1.sp,
                modifier = Modifier.weight(1f),
            )
            Text(
                side.score.toString(), color = colors.ink, fontFamily = ScoreFont,
                fontWeight = FontWeight.Bold, fontSize = 40.sp,
            )
        }
        side.scorers.forEach { PastScorer(it.name, it.goals, colors) }
        if (unnamed > 0) PastScorer(stringResource(R.string.unnamed_short), unnamed, colors)
        if (side.scoreless.isNotEmpty()) {
            Text(
                stringResource(R.string.scoreless, side.scoreless.joinToString(", ")), color = colors.dim,
                fontSize = 14.sp, lineHeight = 20.sp, modifier = Modifier.padding(top = 8.dp),
            )
        }
    }
}

@Composable
private fun PastScorer(name: String, goals: Int, colors: TeamColors) {
    Row(Modifier.fillMaxWidth().padding(vertical = 2.dp)) {
        Text(name, color = colors.ink, fontSize = 16.sp, modifier = Modifier.weight(1f).padding(end = 6.dp))
        Text(goals.toString(), color = colors.ink, fontSize = 16.sp, fontWeight = FontWeight.Bold)
    }
}
