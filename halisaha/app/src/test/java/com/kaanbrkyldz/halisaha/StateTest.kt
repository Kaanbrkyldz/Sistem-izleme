package com.kaanbrkyldz.halisaha

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@RunWith(RobolectricTestRunner::class)
class StateTest {
    private val base = State().addPlayer("Ali", Team.BLACK).addPlayer("Mert", Team.BLACK).addPlayer("Can", Team.WHITE)
    private val later = State.NAME_WINDOW_MS + 1

    @Test fun `isme basinca hem oyuncuya hem takima gol yazar`() {
        val s = base.addPlayerGoal(1, 0).addPlayerGoal(1, 1).addPlayerGoal(3, 2)
        assertEquals(2, s.goalsOf(1))
        assertEquals(0, s.goalsOf(2))
        assertEquals(2, s.score(Team.BLACK))
        assertEquals(1, s.score(Team.WHITE))
    }

    @Test fun `once arti sonra isim tek gol sayilir`() {
        val s = base.addGoal(Team.BLACK, 0).addPlayerGoal(1, 5_000)
        assertEquals(1, s.score(Team.BLACK))
        assertEquals(1, s.goalsOf(1))
    }

    @Test fun `arti uzerinden zaman gectiyse isim yeni gol sayilir`() {
        val s = base.addGoal(Team.BLACK, 0).addPlayerGoal(1, later)
        assertEquals(2, s.score(Team.BLACK))
        assertEquals(1, s.unnamedGoals(Team.BLACK))
    }

    @Test fun `diger takimin artisi oyuncuya yazilmaz`() {
        val s = base.addGoal(Team.WHITE, 0).addPlayerGoal(1, 1)
        assertEquals(1, s.score(Team.BLACK))
        assertEquals(1, s.unnamedGoals(Team.WHITE))
    }

    @Test fun `eksi takimin son golunu oyuncudan da duser ve sifirin altina inmez`() {
        val s = base.addPlayerGoal(2, 0).addPlayerGoal(1, 1).addPlayerGoal(3, 2).removeLastGoal(Team.BLACK)
        assertEquals(0, s.goalsOf(1))
        assertEquals(1, s.goalsOf(2))
        assertEquals(1, s.score(Team.WHITE))
        assertEquals(0, s.removeLastGoal(Team.BLACK).removeLastGoal(Team.BLACK).score(Team.BLACK))
    }

    @Test fun `ayni isim ve bos isim eklenmez`() {
        assertEquals(base, base.addPlayer(" ali ", Team.WHITE))
        assertEquals(base, base.addPlayer("  ", Team.WHITE))
    }

    @Test fun `oynamayan oyuncuya gol yazilmaz`() {
        val s = base.setTeam(1, null)
        assertEquals(s, s.addPlayerGoal(1, 0))
    }

    @Test fun `silinen oyuncunun golu skorda isimsiz kalir`() {
        val s = base.addPlayerGoal(1, 0).removePlayer(1)
        assertEquals(1, s.score(Team.BLACK))
        assertEquals(1, s.unnamedGoals(Team.BLACK))
    }

    @Test fun `mac bitince atanlar ve atamayanlar gecmise yazilir skor sifirlanir`() {
        val s = base.addPlayerGoal(1, 0).addPlayerGoal(1, 1).addGoal(Team.WHITE, 2).finishMatch(99)
        assertEquals(emptyList<Goal>(), s.goals)
        assertEquals(base.players, s.players)
        assertEquals(PastSide(2, listOf(Scorer("Ali", 2)), listOf("Mert")), s.history.single().black)
        assertEquals(PastSide(1, emptyList(), listOf("Can")), s.history.single().white)
    }

    @Test fun `kayit okununca ayni kalir`() {
        val s = base.setTeam(2, null).addPlayerGoal(1, 5).addGoal(Team.WHITE, 6).finishMatch(7).addGoal(Team.BLACK, 8)
        assertEquals(s, State.fromJson(s.toJson()))
        assertNull(State.fromJson(s.toJson()).players[1].team)
        val extra = s.editPlayer(1, "Ali Can", "kartal").copy(onLockScreen = true, voiceNeedsGoal = true)
        assertEquals(extra, State.fromJson(extra.toJson()))
    }

    @Test fun `1_0 surumunun kaydi okunur`() {
        val old = """{"players":[{"id":1,"name":"Ali","team":"BLACK"}],"goals":[{"team":"BLACK","player":1,"at":5}],"history":[]}"""
        assertEquals(State(listOf(Player(1, "Ali", Team.BLACK)), listOf(Goal(Team.BLACK, 1, 5))), State.fromJson(old))
    }

    @Test fun `kisa isim ayni adli iki kiside tam yazilir`() {
        val s = State().addPlayer("Ali Kaya", Team.BLACK).addPlayer("Ali Veli", Team.WHITE).addPlayer("Can Er", Team.WHITE)
        assertEquals(listOf("Ali Kaya", "Ali Veli", "Can"), s.players.map(s::shortName))
    }
}
