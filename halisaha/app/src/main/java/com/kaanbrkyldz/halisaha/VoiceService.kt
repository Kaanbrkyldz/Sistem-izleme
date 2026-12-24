package com.kaanbrkyldz.halisaha

import android.annotation.SuppressLint
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.media.AudioFormat
import android.media.AudioManager
import android.media.AudioRecord
import android.media.MediaRecorder
import android.media.ToneGenerator
import android.os.IBinder
import android.os.SystemClock
import android.speech.tts.TextToSpeech
import android.speech.tts.UtteranceProgressListener
import android.util.Log
import androidx.core.app.ServiceCompat
import androidx.core.content.ContextCompat
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import org.json.JSONArray
import org.json.JSONObject
import org.vosk.Model
import org.vosk.Recognizer
import java.io.File
import kotlin.concurrent.thread

sealed interface VoiceStatus {
    data object Off : VoiceStatus
    data object Preparing : VoiceStatus
    data class Listening(val example: Player?, val lastHeard: String? = null) : VoiceStatus
    data object Failed : VoiceStatus
}

/** Maç boyunca mikrofonu dinler, "Kaan" ya da "Kaan gol attı" denince golü yazar. Ses telefondan çıkmaz. */
class VoiceService : Service() {
    @Volatile private var running = false
    @Volatile private var speakingUntil = 0L
    private var worker: Thread? = null
    private var tts: TextToSpeech? = null
    private var ttsReady = false

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (running) return START_NOT_STICKY
        running = true
        mutableStatus.value = VoiceStatus.Preparing
        ServiceCompat.startForeground(
            this, MatchNotification.ID, MatchNotification.build(this, Store.state(this).value, listening = true),
            ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE,
        )
        tts = TextToSpeech(this) { result ->
            ttsReady = result == TextToSpeech.SUCCESS &&
                (tts?.setLanguage(Turkish) ?: TextToSpeech.LANG_NOT_SUPPORTED) >= TextToSpeech.LANG_AVAILABLE
        }.apply { setOnUtteranceProgressListener(SpeechDone()) }
        worker = thread(name = "ses") {
            try {
                listen()
            } catch (e: Exception) {
                Log.e("VoiceService", "Dinleme durdu", e)
                mutableStatus.value = VoiceStatus.Failed
                stopSelf()
            }
        }
        return START_NOT_STICKY
    }

    override fun onDestroy() {
        running = false
        worker?.join(2_000)
        tts?.shutdown()
        if (mutableStatus.value != VoiceStatus.Failed) mutableStatus.value = VoiceStatus.Off
        ServiceCompat.stopForeground(this, ServiceCompat.STOP_FOREGROUND_REMOVE)
        MatchNotification.refresh(this)
        super.onDestroy()
    }

    @SuppressLint("MissingPermission") // izin, servis başlatılmadan önce ekranda isteniyor
    private fun listen() {
        val modelDir = VoiceModel.unpack(this)
        val vocabulary = VoiceModel.vocabulary(this)
        Model(modelDir.path).use { model ->
            val bufferBytes = maxOf(AudioRecord.getMinBufferSize(RATE, CHANNEL, ENCODING), RATE * 2 * 2)
            val mic = AudioRecord(MediaRecorder.AudioSource.VOICE_RECOGNITION, RATE, CHANNEL, ENCODING, bufferBytes)
            var recognizer: Recognizer? = null
            try {
                check(mic.state == AudioRecord.STATE_INITIALIZED) { "Mikrofon açılamadı" }
                mic.startRecording()
                val chunk = ShortArray(RATE / 5)
                var squad: List<Player>? = null
                var needsGoal = false
                var rules = VoiceRules(emptyList(), vocabulary, false)
                val lastGoalAt = mutableMapOf<Int, Long>()
                while (running) {
                    val read = mic.read(chunk, 0, chunk.size)
                    check(read >= 0) { "Mikrofon okunamadı: $read" }
                    val state = Store.state(this).value
                    val playing = state.players.filter { it.team != null }
                    if (playing != squad || needsGoal != state.voiceNeedsGoal) {
                        squad = playing
                        needsGoal = state.voiceNeedsGoal
                        rules = VoiceRules(playing, vocabulary, needsGoal)
                        recognizer?.close()
                        recognizer = Recognizer(model, RATE.toFloat(), JSONArray(rules.grammar).toString())
                            .apply { setWords(true) }
                        if (running) mutableStatus.value = VoiceStatus.Listening(rules.example)
                    }
                    val now = SystemClock.elapsedRealtime()
                    if (now < speakingUntil) { // uygulama kendi sesini gol sanmasın
                        recognizer?.reset()
                        continue
                    }
                    if (recognizer?.acceptWaveForm(chunk, read) != true) continue
                    val heard = parse(recognizer.result)
                    if (heard.isEmpty()) continue
                    val text = heard.joinToString(" ") { it.word.replace("i\u0307", "i") }
                    mutableStatus.value = VoiceStatus.Listening(rules.example, text)
                    when (val command = rules.command(heard)) {
                        is VoiceCommand.Goal -> {
                            // Gol sevincinde isim defalarca bağırılır; hepsi tek gol.
                            val last = lastGoalAt[command.playerId]
                            if (last == null || now - last > SAME_PLAYER_MS) goal(command.playerId)
                            lastGoalAt[command.playerId] = now
                        }
                        VoiceCommand.Undo -> if (state.goals.isNotEmpty()) {
                            lastGoalAt.clear()
                            Store.update(this) { it.undoLastGoal() }
                            say(getString(R.string.say_undone, score(Team.BLACK), score(Team.WHITE)))
                        }
                        null -> Unit
                    }
                }
            } finally {
                recognizer?.close()
                mic.release()
            }
        }
    }

    private fun goal(playerId: Int) {
        Store.update(this) { it.addPlayerGoal(playerId, System.currentTimeMillis()) }
        val name = Store.state(this).value.let { s -> s.players.find { it.id == playerId }?.let(s::shortName) } ?: return
        say(getString(R.string.say_goal, name, score(Team.BLACK), score(Team.WHITE)))
    }

    private fun score(team: Team) = Store.state(this).value.score(team)

    /** Telefona bakmadan doğru anlaşıldığını duyurur; Türkçe konuşma yoksa bip sesi çalar. */
    private fun say(text: String) {
        val now = SystemClock.elapsedRealtime()
        if (ttsReady) {
            speakingUntil = now + 8_000 // konuşma bitince SpeechDone erkene çeker
            tts?.speak(text, TextToSpeech.QUEUE_FLUSH, null, "gol")
        } else {
            speakingUntil = now + 700
            runCatching {
                ToneGenerator(AudioManager.STREAM_MUSIC, ToneGenerator.MAX_VOLUME).startTone(ToneGenerator.TONE_PROP_ACK, 400)
            }
        }
    }

    private inner class SpeechDone : UtteranceProgressListener() {
        private fun done() { speakingUntil = SystemClock.elapsedRealtime() + 400 }
        override fun onStart(id: String?) = Unit
        override fun onDone(id: String?) = done()
        @Deprecated("Deprecated in Java") override fun onError(id: String?) = done()
        override fun onError(id: String?, code: Int) = done()
    }

    companion object {
        private const val RATE = 16_000
        private const val CHANNEL = AudioFormat.CHANNEL_IN_MONO
        private const val ENCODING = AudioFormat.ENCODING_PCM_16BIT
        private const val SAME_PLAYER_MS = 10_000L

        private val mutableStatus = MutableStateFlow<VoiceStatus>(VoiceStatus.Off)
        val status: StateFlow<VoiceStatus> = mutableStatus
        val isActive get() = status.value is VoiceStatus.Preparing || status.value is VoiceStatus.Listening

        fun start(context: Context) =
            ContextCompat.startForegroundService(context, Intent(context, VoiceService::class.java))

        fun stop(context: Context) {
            context.stopService(Intent(context, VoiceService::class.java))
        }

        fun parse(result: String): List<Heard> {
            val words = JSONObject(result).optJSONArray("result") ?: return emptyList()
            return (0 until words.length()).map { words.getJSONObject(it) }
                .map { Heard(it.getString("word"), it.getDouble("conf")) }
        }
    }
}

/** APK içindeki konuşma modeli. */
object VoiceModel {
    private const val ASSETS = "ses-modeli"

    fun vocabulary(context: Context): Vocabulary = Vocabulary.read(context.assets.open("$ASSETS/Gr.fst"))

    /** Kitaplık modeli dosya yolundan okuduğu için ilk kullanımda telefona açılır. */
    @Synchronized
    fun unpack(context: Context): File {
        val target = File(context.noBackupFilesDir, "$ASSETS-tr-0.3")
        if (target.exists()) return target
        val partial = File(context.noBackupFilesDir, "$ASSETS-yarim").apply { deleteRecursively() }
        copy(context, ASSETS, partial)
        check(partial.renameTo(target)) { "Ses modeli kaydedilemedi" }
        return target
    }

    private fun copy(context: Context, path: String, to: File) {
        val children = context.assets.list(path).orEmpty()
        if (children.isEmpty()) {
            context.assets.open(path).use { input -> to.outputStream().use { input.copyTo(it) } }
        } else {
            to.mkdirs()
            children.forEach { copy(context, "$path/$it", File(to, it)) }
        }
    }
}
