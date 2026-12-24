package com.kaanbrkyldz.halisaha

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.ByteArrayOutputStream
import java.nio.ByteBuffer
import java.nio.ByteOrder

class VoiceTest {
    private val vocabulary = Vocabulary(
        setOf("kaan", "can", "mert", "i\u0307brahim", "öztürk", "tuna", "han", "yılmaz", "ali", "veli", "kaya", "burak", "selen"),
    )
    private fun squad(vararg names: String) = names.mapIndexed { i, n -> Player(i + 1, n, Team.BLACK) }
    private fun rules(vararg names: String, needsGoal: Boolean = false) = VoiceRules(squad(*names), vocabulary, needsGoal)
    private fun say(text: String, confidence: Double = 1.0) = text.split(' ').map { Heard(it, confidence) }

    @Test fun `isim tek basina veya golle soylenince yazilir`() {
        val r = rules("Kaan", "Mert")
        assertEquals(VoiceCommand.Goal(1), r.command(say("kaan")))
        assertEquals(VoiceCommand.Goal(2), r.command(say("mert gol attı")))
        assertEquals(VoiceCommand.Goal(1), r.command(say("gol kaan kaan")))
    }

    @Test fun `mac icindeki seslenme gol sayilmaz`() {
        val r = rules("Kaan", "Mert")
        assertNull(r.command(say("kaan pas ver")))
        assertNull(r.command(say("kaan mert")))
        assertNull(r.command(say("kaan", confidence = 0.6)))
        assertNull(r.command(say("gol")))
        assertNull(r.command(emptyList()))
    }

    @Test fun `gol sarti acikken isim yetmez`() {
        val r = rules("Kaan", needsGoal = true)
        assertNull(r.command(say("kaan")))
        assertEquals(VoiceCommand.Goal(1), r.command(say("kaan gol")))
    }

    @Test fun `geri al son golu siler`() {
        assertEquals(VoiceCommand.Undo, rules("Kaan").command(say("geri al")))
        assertNull(rules("Kaan").command(say("geri")))
    }

    @Test fun `modelin farkli yazdigi isimler bulunur`() {
        assertEquals(listOf("i\u0307brahim"), vocabulary.phrases("İbrahim"))
        assertEquals(listOf("öztürk"), vocabulary.phrases("ozturk"))
        assertEquals(listOf("tuna han"), vocabulary.phrases("Tunahan"))
        assertEquals(emptyList<String>(), vocabulary.phrases("zumbajeo"))
        assertEquals(VoiceCommand.Goal(1), rules("Tunahan").command(say("tuna han gol")))
    }

    @Test fun `ilk isim taninmiyorsa soyadi, o da yoksa sesli ad kullanilir`() {
        assertEquals(VoiceCommand.Goal(1), rules("Fevzullah Yılmaz").command(say("yılmaz")))
        assertEquals("Kaan", rules("zumbajeo", "Kaan").example?.name)
        val nick = Player(1, "zumbajeo", Team.BLACK, voiceName = "Kaya")
        assertEquals(VoiceCommand.Goal(1), VoiceRules(listOf(nick), vocabulary, false).command(say("kaya")))
    }

    @Test fun `ayni adli iki kisiden hangisi belli degilse yazilmaz`() {
        val r = rules("Ali Kaya", "Ali Veli")
        assertNull(r.command(say("ali")))
        assertEquals(VoiceCommand.Goal(1), r.command(say("kaya")))
        assertEquals(VoiceCommand.Goal(2), r.command(say("ali veli")))
        assertNull(rules("Ali", "Ali").command(say("ali")))
    }

    @Test fun `isim kelimesi dolgu listesinde iki kez yer almaz`() {
        val grammar = rules("Kaan").grammar
        assertTrue("kaan" in grammar && "pas" in grammar && "geri al" in grammar)
        assertFalse(grammar.groupingBy { it }.eachCount().any { it.value > 1 })
    }

    @Test fun `kelime listesi model dosyasindan okunur`() {
        val words = listOf("<eps>", "kaan", "öztürk")
        val out = ByteArrayOutputStream().apply { write(ByteArray(13) { 7 }) }
        fun le(size: Int, put: ByteBuffer.() -> Unit) =
            out.write(ByteBuffer.allocate(size).order(ByteOrder.LITTLE_ENDIAN).apply(put).array())
        fun string(s: String) = s.toByteArray().let { le(4) { putInt(it.size) }; out.write(it) }
        le(4) { putInt(0x7eb2fb74) }; string("words.txt"); le(16) { putLong(3); putLong(words.size.toLong()) }
        words.forEachIndexed { i, w -> string(w); le(8) { putLong(i.toLong()) } }
        val read = Vocabulary.read((out.toByteArray() + ByteArray(50)).inputStream())
        assertEquals(listOf("kaan"), read.phrases("Kaan"))
        assertEquals(listOf("öztürk"), read.phrases("ozturk"))
        assertEquals(emptyList<String>(), read.phrases("mert"))
    }
}
