package com.kaanbrkyldz.halisaha

import org.json.JSONArray
import org.json.JSONObject

enum class Team { BLACK, WHITE }

/**
 * [team] null ise oyuncu kayıtlı ama bu maçta oynamıyor.
 * [voiceName] isim sesle tanınmıyorsa maçta söylenecek ad.
 * [lineupName] kadro ekran görüntüsündeki yazılışı; isim sonradan değişse de haftaya aynı kişiyi bulmak için.
 */
data class Player(
    val id: Int,
    val name: String,
    val team: Team?,
    val voiceName: String? = null,
    val lineupName: String? = null,
)

/** [playerId] null ise golü kimin attığı yazılmamış. */
data class Goal(val team: Team, val playerId: Int?, val at: Long)

data class Scorer(val name: String, val goals: Int)

/** Biten maçın bir tarafı. İsimler kopyalanır; oyuncu sonradan silinse de geçmiş bozulmaz. */
data class PastSide(val score: Int, val scorers: List<Scorer>, val scoreless: List<String>)

data class PastMatch(val endedAt: Long, val black: PastSide, val white: PastSide)

data class State(
    val players: List<Player> = emptyList(),
    val goals: List<Goal> = emptyList(),
    val history: List<PastMatch> = emptyList(),
    /** Skor kilit ekranında bildirim olarak dursun mu. */
    val onLockScreen: Boolean = false,
    /** Sesli komutta isim tek başına yetmesin, "gol" de densin. */
    val voiceNeedsGoal: Boolean = false,
) {
    fun squad(team: Team) = players.filter { it.team == team }
    fun score(team: Team) = goals.count { it.team == team }
    fun goalsOf(playerId: Int) = goals.count { it.playerId == playerId }
    /** Dar yerler için: ilk isim bu maçta tekse o, değilse tam isim. */
    fun shortName(player: Player): String {
        val first = player.name.substringBefore(' ')
        val shared = players.any { it.id != player.id && it.team != null && it.name.substringBefore(' ').equals(first, true) }
        return if (shared) player.name else first
    }

    fun unnamedGoals(team: Team) = goals.count { it.team == team && it.playerId == null }

    fun addGoal(team: Team, now: Long) = copy(goals = goals + Goal(team, null, now))

    /**
     * Oyuncuya ve takımına gol yazar. Az önce o takımın + düğmesine basıldıysa yeni gol eklemez,
     * o golü oyuncuya yazar: "önce +, sonra isim" alışkanlığı skoru iki kez artırmasın.
     */
    fun addPlayerGoal(playerId: Int, now: Long): State {
        val team = players.find { it.id == playerId }?.team ?: return this
        val last = goals.lastOrNull()
        val justPressedPlus = last != null && last.team == team && last.playerId == null &&
            now - last.at in 0..NAME_WINDOW_MS
        val earlier = if (justPressedPlus) goals.dropLast(1) else goals
        return copy(goals = earlier + Goal(team, playerId, now))
    }

    /** Takımın son golünü siler; golü bir oyuncu attıysa onun sayısı da azalır. */
    fun removeLastGoal(team: Team): State {
        val index = goals.indexOfLast { it.team == team }
        return if (index < 0) this else copy(goals = goals.filterIndexed { i, _ -> i != index })
    }

    /** Hangi takımın olduğuna bakmadan en son yazılan golü siler. */
    fun undoLastGoal() = copy(goals = goals.dropLast(1))

    fun hasPlayer(name: String) = players.any { it.name.equals(name.trim(), ignoreCase = true) }

    fun addPlayer(name: String, team: Team): State {
        val clean = name.trim()
        if (clean.isEmpty() || hasPlayer(clean)) return this
        return copy(players = players + Player((players.maxOfOrNull { it.id } ?: 0) + 1, clean, team))
    }

    fun setTeam(playerId: Int, team: Team?) =
        copy(players = players.map { if (it.id == playerId) it.copy(team = team) else it })

    fun editPlayer(playerId: Int, name: String, voiceName: String?): State {
        val clean = name.trim()
        if (clean.isEmpty() || players.any { it.id != playerId && it.name.equals(clean, ignoreCase = true) }) return this
        return copy(players = players.map {
            if (it.id == playerId) it.copy(name = clean, voiceName = voiceName?.trim()?.ifEmpty { null }) else it
        })
    }

    /** Oyuncunun bu maçtaki golleri skorda kalır, isimsiz gole döner. */
    fun removePlayer(playerId: Int) = copy(
        players = players.filter { it.id != playerId },
        goals = goals.map { if (it.playerId == playerId) it.copy(playerId = null) else it },
    )

    /** Maçı geçmişe yazar, skoru sıfırlar, bildirimi kaldırır; kadro aynı kalır. */
    fun finishMatch(now: Long) = copy(
        goals = emptyList(),
        history = listOf(PastMatch(now, side(Team.BLACK), side(Team.WHITE))) + history,
        onLockScreen = false,
    )

    fun deletePast(match: PastMatch) = copy(history = history - match)

    private fun side(team: Team): PastSide {
        val scorers = goals.filter { it.team == team && it.playerId != null }
            .groupingBy { it.playerId }.eachCount()
            .mapNotNull { (id, count) -> players.find { it.id == id }?.let { Scorer(it.name, count) } }
            .sortedByDescending { it.goals }
        return PastSide(score(team), scorers, squad(team).filter { goalsOf(it.id) == 0 }.map { it.name })
    }

    fun toJson(): String = JSONObject()
        .put("players", JSONArray(players.map {
            JSONObject().put("id", it.id).put("name", it.name).putOpt("team", it.team?.name)
                .putOpt("voiceName", it.voiceName).putOpt("lineupName", it.lineupName)
        }))
        .put("goals", JSONArray(goals.map {
            JSONObject().put("team", it.team.name).putOpt("player", it.playerId).put("at", it.at)
        }))
        .put("history", JSONArray(history.map {
            JSONObject().put("endedAt", it.endedAt).put("black", it.black.toJson()).put("white", it.white.toJson())
        }))
        .put("onLockScreen", onLockScreen)
        .put("voiceNeedsGoal", voiceNeedsGoal)
        .toString()

    companion object {
        const val NAME_WINDOW_MS = 20_000L

        fun fromJson(text: String): State {
            val json = JSONObject(text)
            return State(
                players = json.getJSONArray("players").objects().map {
                    Player(
                        it.getInt("id"), it.getString("name"), it.optString("team").toTeam(),
                        it.optString("voiceName").ifEmpty { null }, it.optString("lineupName").ifEmpty { null },
                    )
                },
                goals = json.getJSONArray("goals").objects().map {
                    Goal(Team.valueOf(it.getString("team")), if (it.has("player")) it.getInt("player") else null, it.getLong("at"))
                },
                history = json.getJSONArray("history").objects().map {
                    PastMatch(it.getLong("endedAt"), it.getJSONObject("black").toSide(), it.getJSONObject("white").toSide())
                },
                onLockScreen = json.optBoolean("onLockScreen"),
                voiceNeedsGoal = json.optBoolean("voiceNeedsGoal"),
            )
        }
    }
}

private fun String.toTeam() = Team.entries.find { it.name == this }

private fun JSONArray.objects() = (0 until length()).map { getJSONObject(it) }

private fun PastSide.toJson() = JSONObject()
    .put("score", score)
    .put("scorers", JSONArray(scorers.map { JSONObject().put("name", it.name).put("goals", it.goals) }))
    .put("scoreless", JSONArray(scoreless))

private fun JSONObject.toSide(): PastSide {
    val names = getJSONArray("scoreless")
    return PastSide(
        getInt("score"),
        getJSONArray("scorers").objects().map { Scorer(it.getString("name"), it.getInt("goals")) },
        (0 until names.length()).map { names.getString(it) },
    )
}
