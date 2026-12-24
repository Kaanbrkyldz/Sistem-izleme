package com.kaanbrkyldz.halisaha

import java.io.BufferedInputStream
import java.io.DataInputStream
import java.io.InputStream
import java.util.Locale

val Turkish: Locale = Locale.forLanguageTag("tr-TR")

/** Ses modelinin bildiği kelimeler. Model, listesinde olmayan bir ismi hiç duyamaz. */
class Vocabulary(private val words: Set<String>) {

    /** [text] söylendiğinde modelden gelebilecek yazılışlar; tanınamıyorsa boş. */
    fun phrases(text: String): List<String> {
        val parts = text.lowercase(Turkish).split(Regex("[^\\p{L}]+")).filter { it.isNotEmpty() }
        if (parts.isEmpty()) return emptyList()
        return parts.map(::spellings).reduce { heads, tails -> heads.flatMap { h -> tails.map { "$h $it" } } }.take(8)
    }

    private fun spellings(word: String): List<String> {
        val known = known(word)
        if (known.isNotEmpty()) return known
        // "Tunahan" yoksa "tuna han" aynı ses. Çok kısa parçalar rastgele eşleştiği için en az 3 harf.
        for (cut in 3..word.length - 3) {
            val head = known(word.take(cut))
            val tail = known(word.drop(cut))
            if (head.isNotEmpty() && tail.isNotEmpty()) return listOf("${head.first()} ${tail.first()}")
        }
        return emptyList()
    }

    /** Kelimenin kendisi, yoksa Türkçe harfsiz yazılmış hâlinin karşılıkları (ozturk → öztürk). */
    private fun known(word: String): List<String> {
        inModel(word)?.let { return listOf(it) }
        if (word.count { it in LOOKALIKES } > 6) return emptyList()
        return word.fold(listOf("")) { made, c -> made.flatMap { m -> (LOOKALIKES[c] ?: "$c").map { m + it } } }
            .mapNotNull(::inModel)
    }

    // Model "İbrahim"i küçültürken i'nin üstüne ayrı bir nokta karakteri bırakmış.
    private fun inModel(word: String): String? =
        word.takeIf { it in words } ?: "i\u0307${word.drop(1)}".takeIf { word.startsWith('i') && it in words }

    companion object {
        private val LOOKALIKES = mapOf('o' to "oö", 'u' to "uü", 'i' to "iı", 's' to "sş", 'c' to "cç", 'g' to "gğ")
        private const val SYMBOL_TABLE = 0x7eb2fb74

        /** Kelime listesi, modelin Gr.fst dosyasının başındaki OpenFst sembol tablosunda durur. */
        fun read(graph: InputStream): Vocabulary = DataInputStream(BufferedInputStream(graph, 1 shl 16)).use { input ->
            var last4 = 0
            while (last4 != SYMBOL_TABLE) last4 = (last4 ushr 8) or (input.readUnsignedByte() shl 24)
            fun int() = Integer.reverseBytes(input.readInt())
            fun long() = java.lang.Long.reverseBytes(input.readLong())
            fun string() = ByteArray(int()).also(input::readFully).toString(Charsets.UTF_8)
            string()
            long()
            val size = long().toInt()
            Vocabulary(HashSet<String>(size * 2).apply { repeat(size) { add(string()); long() } })
        }
    }
}

/** Modelin duyduğu bir kelime; [confidence] 0-1. */
data class Heard(val word: String, val confidence: Double)

sealed interface VoiceCommand {
    data class Goal(val playerId: Int) : VoiceCommand
    data object Undo : VoiceCommand
}

/** Bu maçta kimin hangi sözle çağrılacağı ve duyulan sözden komut çıkarma. */
class VoiceRules(squad: List<Player>, vocabulary: Vocabulary, private val needsGoal: Boolean) {

    private val callNames: Map<Int, List<String>> = squad.associate { it.id to callNames(it, squad, vocabulary) }

    /** Söz → oyuncu. İki oyuncuya birden uyan söz kimseye yazılmaz. */
    private val owners: Map<List<String>, Int> = callNames
        .flatMap { (id, phrases) -> phrases.map { it.split(' ') to id } }
        .groupBy({ it.first }, { it.second })
        .filterValues { it.distinct().size == 1 }
        .mapValues { it.value.first() }

    /** Sesle çağrılabilen ilk oyuncu; ekranda örnek olarak gösterilir. */
    val example: Player? = squad.firstOrNull { it.id in owners.values }

    /** Modelin dinleyeceği söz listesi. */
    val grammar: List<String> = run {
        val names = owners.keys.map { it.joinToString(" ") }
        val nameWords = owners.keys.flatten().toSet()
        // Model listede olmayan kelimeyi sessizce atlar; "Kaan pas ver"i "Kaan"dan ayırmak için
        // sahada çok söylenen kelimeleri de tanıması gerekir.
        names + GOAL_WORDS + UNDO.joinToString(" ") + PITCH_TALK.filter { it !in nameWords } + "[unk]"
    }

    /** Bir seferde duyulan söz. İsimle birlikte başka kelime varsa ("Kaan pas ver") gol sayılmaz. */
    fun command(heard: List<Heard>): VoiceCommand? {
        val words = heard.map { it.word }
        if (words == UNDO && heard.all { it.confidence >= SURE }) return VoiceCommand.Undo

        val called = mutableSetOf<Int>()
        var sure = true
        var saidGoal = false
        var otherWords = false
        var i = 0
        while (i < words.size) {
            val phrase = owners.keys.filter { words.drop(i).take(it.size) == it }.maxByOrNull { it.size }
            when {
                phrase != null -> {
                    called += owners.getValue(phrase)
                    sure = sure && heard.subList(i, i + phrase.size).all { it.confidence >= SURE }
                }
                words[i] in GOAL_WORDS -> saidGoal = true
                else -> otherWords = true
            }
            i += phrase?.size ?: 1
        }
        val player = called.singleOrNull()
        if (player == null || !sure) return null
        val enough = saidGoal || !needsGoal && !otherWords
        return if (enough) VoiceCommand.Goal(player) else null
    }

    companion object {
        const val SURE = 0.8
        private val UNDO = listOf("geri", "al")
        private val GOAL_WORDS = listOf("gol", "golü", "attı")
        private val PITCH_TALK = ("pas at şut koş top ver bana buraya hadi bravo taç kaleci kanka tamam evet hayır " +
            "bir iki üç ya ne bu da de var yok çok iyi güzel geri dön tut çek adam orta su saat hakem oldu dakika " +
            "arkanda bırak onu dışarı kim gelecek haftaya sen ben o gel git").split(' ')

        /** Oyuncunun sesle çağrılabileceği sözler; boşsa sesle tanınmaz. */
        fun callNames(player: Player, squad: List<Player>, vocabulary: Vocabulary): List<String> {
            player.voiceName?.let { return vocabulary.phrases(it) }
            val words = player.name.split(' ').filter { it.isNotBlank() }
            val others = squad.filter { it.id != player.id }.flatMap { (it.voiceName ?: it.name).split(' ') }
            val single = words.filter { w -> others.none { it.equals(w, ignoreCase = true) } }
                .firstNotNullOfOrNull { w -> vocabulary.phrases(w).ifEmpty { null } }.orEmpty()
            val full = if (words.size > 1) vocabulary.phrases(player.name) else emptyList()
            return (single + full).distinct()
        }
    }
}
