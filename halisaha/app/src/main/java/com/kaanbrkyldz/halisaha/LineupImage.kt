package com.kaanbrkyldz.halisaha

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Color
import android.net.Uri
import com.google.android.gms.tasks.Tasks
import com.google.mlkit.vision.common.InputImage
import com.google.mlkit.vision.text.TextRecognition
import com.google.mlkit.vision.text.latin.TextRecognizerOptions
import java.io.IOException

/** Kadro ekran görüntüsünü telefonda okur; resim hiçbir yere gönderilmez. Arka planda çağrılmalı. */
object LineupImage {
    fun read(context: Context, image: Uri): List<Seen> {
        val bitmap = context.contentResolver.openInputStream(image)?.use(BitmapFactory::decodeStream)
            ?: throw IOException("Resim açılamadı")
        return read(bitmap)
    }

    fun read(bitmap: Bitmap): List<Seen> {
        val text = TextRecognition.getClient(TextRecognizerOptions.DEFAULT_OPTIONS).use {
            Tasks.await(it.process(InputImage.fromBitmap(bitmap, 0)))
        }
        val words = text.textBlocks.flatMap { it.lines }.flatMap { it.elements }.mapNotNull { e ->
            e.boundingBox?.let { Word(e.text, it.left, it.top, it.right, it.bottom) }
        }
        return LineupParser.parse(words, bitmap.width) { if (isLight(bitmap, it)) Team.WHITE else Team.BLACK }
    }

    /** İsmin çevresindeki zemin açık renk mi: beyaz takım beyaz, siyah takım siyah zeminde durur. */
    private fun isLight(bitmap: Bitmap, word: Word): Boolean {
        val gap = (word.bottom - word.top) / 4
        val points = listOf(word.left - gap to word.top - gap, word.left - gap to word.bottom + gap, word.left - gap to word.centerY.toInt())
        val light = points.map { (x, y) ->
            Color.luminance(bitmap.getPixel(x.coerceIn(0, bitmap.width - 1), y.coerceIn(0, bitmap.height - 1)))
        }.sorted()
        return light[1] > 0.4f
    }
}
