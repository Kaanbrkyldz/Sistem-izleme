package com.kaanbrkyldz.halisaha

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class LineupTest {
    /** Kadrova ekranının ölçüleriyle, uydurma isimlerle bir görüntü. */
    private val width = 900
    private val words = mutableListOf<Word>()

    private fun word(text: String, x: Int, y: Int, perChar: Int = 13): Word =
        Word(text, x, y - 14, x + text.length * perChar, y + 14).also { words += it }

    private fun player(name: String, centerX: Int, y: Int, rating: Int) {
        word("$rating", centerX + 43, y - 38)
        var x = centerX - (name.length * 13) / 2
        name.split(' ').forEach { x = word(it, x, y).right + 13 }
    }

    private fun read(): List<Seen> {
        words.clear()
        word("22:59", 56, 40); word("17", 800, 40); word("Cuma", 160, 148); word("10", 300, 148); word("11", 365, 148)
        word("KUZEY", 71, 256, 22); word("BEYAZI", 227, 256, 20); word("GEN", 725, 256); word("72", 790, 256)
        word("T", 435, 310, 30); player("Tarık", 449, 399, 75)
        word("VS", 237, 496, 35); player("veli sarı", 272, 585, 64); player("Cenk Yıldız", 626, 585, 77)
        word("VS", 423, 1042, 28)
        player("ilyas", 183, 1452, 66); player("santos", 449, 1452, 73); player("usta kemal demi…", 715, 1452, 78)
        // Alt takımın adı, son oyuncunun adıyla aynı satırda
        player("Sedat Bora", 449, 1824, 83); word("GÜNEY", 71, 1830, 19); word("SİYAHI", 237, 1830, 18)
        word("GEN", 725, 1830); word("76", 790, 1830); word("Provayı", 390, 1962); word("izle", 510, 1962)
        return LineupParser.parse(words, width) { if (it.top < 1042) Team.WHITE else Team.BLACK }
    }

    @Test fun `sadece oyuncular okunur, baslik ve takim adi okunmaz`() {
        assertEquals(
            mapOf(
                Team.WHITE to setOf("Tarık", "Veli Sarı", "Cenk Yıldız"),
                Team.BLACK to setOf("İlyas", "Santos", "Usta Kemal", "Sedat Bora"),
            ),
            read().groupBy({ it.team }, { it.name }).mapValues { it.value.toSet() },
        )
    }

    @Test fun `kadro kurulur, gelmeyen yok olur, goller ve gecmis kalir`() {
        val before = State().addPlayer("Cenk", Team.BLACK).addPlayer("Gelmeyen", Team.WHITE).addGoal(Team.WHITE, 1)
        val after = before.applyLineup(read())
        assertEquals(Team.WHITE, after.players.first { it.id == 1 }.team)
        assertEquals("Cenk", after.players.first { it.id == 1 }.name)
        assertNull(after.players.first { it.name == "Gelmeyen" }.team)
        assertEquals(8, after.players.size)
        assertEquals(3, after.squad(Team.WHITE).size)
        assertEquals(4, after.squad(Team.BLACK).size)
        assertEquals(before.goals, after.goals)
        assertEquals("Gelmeyen", after.players.last().name)
    }

    @Test fun `ayni goruntu tekrar gelince ve isim degistirilmisken kopya olusmaz`() {
        val first = State().applyLineup(read())
        val id = first.players.first { it.name == "Usta Kemal" }.id
        val renamed = first.editPlayer(id, "Kemal Abi", "kemal")
        val again = renamed.applyLineup(read())
        assertEquals(renamed.players.toSet(), again.players.toSet())
    }

    @Test fun `yanlis okunan harf ayni kisiye gider, kisa isimler karismaz`() {
        val s = State().addPlayer("Abdurrahman", Team.BLACK).addPlayer("Can", Team.BLACK)
        val m = s.matchLineup(listOf(Seen("Abdurrahrnan", "Abdurrahrnan", Team.WHITE), Seen("Cem", "Cem", Team.WHITE)))
        assertEquals(listOf("Abdurrahman", null), m.values.map { it?.name })
    }
}
