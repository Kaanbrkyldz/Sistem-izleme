package com.kaanbrkyldz.halisaha

import kotlin.math.abs

/** Resimde okunan bir kelime ve yeri. */
data class Word(val text: String, val left: Int, val top: Int, val right: Int, val bottom: Int) {
    val centerX get() = (left + right) / 2f
    val centerY get() = (top + bottom) / 2f
}

/** Ekran görüntüsünde bulunan oyuncu. [raw] resimdeki yazılış, [name] düzeltilmiş hâli. */
data class Seen(val raw: String, val name: String, val team: Team)

/**
 * Kadrova'nın saha görünümünü okur. Her oyuncunun resminin sağ altında puanı, onun altında ortalanmış
 * adı vardır; bu yüzden puandan yola çıkılır. Takım adları, başlık ve baş harfler böylece elenir.
 */
object LineupParser {
    // Kadrova ekranından ölçülen oranlar (genişliğe göre): isim, puanın bu kadar solunda ve altında.
    private const val NAME_LEFT = 0.062f
    private const val NAME_BELOW = 0.0425f

    fun parse(words: List<Word>, width: Int, teamAt: (Word) -> Team): List<Seen> {
        val taken = mutableSetOf<Word>()
        return words.filter { it.text.matches(Regex("\\d{2}")) }.sortedBy { it.top }.mapNotNull { badge ->
            val x = badge.centerX - NAME_LEFT * width
            val y = badge.centerY + NAME_BELOW * width
            val row = words
                .filter { it !in taken && abs(it.centerY - y) < 0.022f * width && it.text.any(Char::isLetter) }
                .sortedBy { it.left }
            val name = centeredOn(x, row, width) ?: return@mapNotNull null
            taken += name
            val raw = name.joinToString(" ") { it.text }
            Seen(raw, clean(raw), teamAt(name.first()))
        }.filter { it.name.isNotEmpty() }
    }

    /**
     * Ortası [x]'e denk gelen en uzun kelime dizisi. Alt takımın adı son oyuncunun adıyla aynı satırda
     * durduğu için satırın tamamı değil, puanın altına ortalanan kısmı alınır. Yan yana oyuncuların
     * adları arasında geniş boşluk olur; dizi orada kesilir.
     */
    private fun centeredOn(x: Float, row: List<Word>, width: Int): List<Word>? {
        val runs = row.indices.flatMap { a -> (a until row.size).map { b -> row.subList(a, b + 1) } }
            .filter { run -> run.zipWithNext().all { (l, r) -> r.left - l.right < 0.035f * width } }
        fun offset(run: List<Word>) = abs((run.first().left + run.last().right) / 2f - x)
        return runs.filter { offset(it) < 0.022f * width }.maxByOrNull { it.last().right - it.first().left }
            ?: runs.minByOrNull(::offset)?.takeIf { offset(it) < 0.05f * width }
    }

    /** "usta kemal demi…" → "Usta Kemal": üç noktayla kesilen son kelime yarım olduğu için atılır. */
    private fun clean(raw: String): String {
        val cut = raw.trimEnd().let { it.endsWith("…") || it.endsWith("..") }
        val words = raw.split(' ').map { it.trim('.', '…', ',') }.filter { it.isNotEmpty() }
        return (if (cut && words.size > 1) words.dropLast(1) else words).joinToString(" ") { word ->
            word.lowercase(Turkish).replaceFirstChar { it.titlecase(Turkish) }
        }
    }
}

/**
 * Görüntüdeki kadroyu kurar: bulunanlar takımına geçer, yeni isimler eklenir, görüntüde olmayanlar "Yok" olur.
 * Bu haftanın oyuncuları listenin başına alınır.
 */
fun State.applyLineup(seen: List<Seen>): State {
    val matches = matchLineup(seen)
    var nextId = (players.maxOfOrNull { it.id } ?: 0) + 1
    val playing = seen.map { s ->
        matches[s]?.copy(team = s.team, lineupName = s.raw) ?: Player(nextId++, s.name, s.team, lineupName = s.raw)
    }
    val ids = playing.map { it.id }.toSet()
    return copy(players = playing + players.filter { it.id !in ids }.map { it.copy(team = null) })
}

/** Görüntüdeki her ismin kayıtlı oyuncusu; yeni biriyse null. */
fun State.matchLineup(seen: List<Seen>): Map<Seen, Player?> {
    val free = players.toMutableList()
    val found = seen.associateWithTo(LinkedHashMap<Seen, Player?>()) { null }
    // Kesin eşleşmeler önce: benzer isimli biri, asıl kişinin yerini kapmasın.
    val rules = listOf<(Seen, Player) -> Boolean>(
        { s, p -> p.lineupName != null && fold(p.lineupName) == fold(s.raw) },
        { s, p -> fold(p.name) == fold(s.name) },
        { s, p -> close(fold(p.lineupName ?: p.name), fold(s.raw)) || close(fold(p.name), fold(s.name)) },
        { s, p -> ' ' !in p.name && fold(p.name) == fold(s.name.substringBefore(' ')) },
    )
    for (rule in rules) for (s in seen) {
        if (found[s] != null) continue
        val player = free.filter { rule(s, it) }.singleOrNull() ?: continue
        found[s] = player
        free -= player
    }
    return found
}

/** Büyük/küçük harf, Türkçe harf ve boşluk farkını yok sayar. */
private fun fold(text: String) = text.lowercase(Turkish).map {
    when (it) { 'ı' -> 'i'; 'ş' -> 's'; 'ğ' -> 'g'; 'ç' -> 'c'; 'ö' -> 'o'; 'ü' -> 'u'; else -> it }
}.filter { it.isLetterOrDigit() }.joinToString("")

/** Resimden okurken bir-iki harf yanlış çıkmış olabilir; kısa isimlerde (Can/Cem) hoşgörü yok. */
private fun close(a: String, b: String): Boolean {
    val allowed = when (minOf(a.length, b.length)) { in 0..5 -> 0; in 6..9 -> 1; else -> 2 }
    if (abs(a.length - b.length) > allowed) return false
    var row = IntArray(b.length + 1) { it }
    for (i in a.indices) {
        val next = IntArray(b.length + 1).also { it[0] = i + 1 }
        for (j in b.indices) next[j + 1] = minOf(row[j + 1] + 1, next[j] + 1, row[j] + if (a[i] == b[j]) 0 else 1)
        row = next
    }
    return row[b.length] <= allowed
}
