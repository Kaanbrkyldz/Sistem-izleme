import java.net.URI
import java.security.MessageDigest
import java.util.Properties
import java.util.zip.ZipInputStream

plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose")
}

// Yayın imzası: halisaha/keystore.properties varsa onunla, yoksa debug anahtarıyla imzalanır.
val signingFile = rootProject.file("keystore.properties")
val signing = Properties().apply { if (signingFile.exists()) signingFile.inputStream().use { load(it) } }

/** Türkçe konuşma modelini (Apache 2.0, 35 MB) indirir; büyük olduğu için depoda durmaz. */
abstract class FetchVoiceModel : DefaultTask() {
    @get:Input abstract val url: Property<String>
    @get:Input abstract val sha256: Property<String>
    @get:OutputDirectory abstract val outputDir: DirectoryProperty

    @TaskAction
    fun fetch() {
        val zip = URI(url.get()).toURL().openStream().use { it.readBytes() }
        val actual = MessageDigest.getInstance("SHA-256").digest(zip).joinToString("") { "%02x".format(it) }
        check(actual == sha256.get()) { "Ses modelinin SHA-256 değeri tutmuyor: $actual" }
        val target = outputDir.get().asFile.resolve("ses-modeli")
        target.deleteRecursively()
        ZipInputStream(zip.inputStream()).use { input ->
            generateSequence { input.nextEntry }.filter { !it.isDirectory }.forEach { entry ->
                val file = target.resolve(entry.name.substringAfter('/')).normalize()
                check(file.startsWith(target)) { "Beklenmeyen dosya yolu: ${entry.name}" }
                file.parentFile.mkdirs()
                file.outputStream().use { input.copyTo(it) }
            }
        }
    }
}

val fetchVoiceModel = tasks.register<FetchVoiceModel>("fetchVoiceModel") {
    url = "https://alphacephei.com/vosk/models/vosk-model-small-tr-0.3.zip"
    sha256 = "8c8d07cec1bce31add14967c16891c84152cdf76d391e33c08278119b9ea96e5"
}

androidComponents.onVariants { variant ->
    variant.sources.assets?.addGeneratedSourceDirectory(fetchVoiceModel, FetchVoiceModel::outputDir)
}

android {
    namespace = "com.kaanbrkyldz.halisaha"
    compileSdk = 36

    defaultConfig {
        applicationId = "com.kaanbrkyldz.halisaha"
        minSdk = 26
        targetSdk = 36
        versionCode = 3
        versionName = "1.1"
        // Telefonların tamamı ARM. Emülatörde denemek için: -Pemulator
        ndk.abiFilters += listOf("arm64-v8a", "armeabi-v7a")
        if (providers.gradleProperty("emulator").isPresent) ndk.abiFilters += "x86_64"
    }

    signingConfigs {
        if (signingFile.exists()) create("release") {
            storeFile = rootProject.file(signing.getProperty("storeFile"))
            storePassword = signing.getProperty("storePassword")
            keyAlias = signing.getProperty("keyAlias")
            keyPassword = signing.getProperty("keyPassword")
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
            signingConfig = signingConfigs.findByName("release") ?: signingConfigs.getByName("debug")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    buildFeatures { compose = true }
    // Kitaplıkları APK içinde sıkıştırır; indirilen dosya belirgin küçülür.
    packaging.jniLibs.useLegacyPackaging = true
    testOptions { unitTests.isIncludeAndroidResources = true }
}

kotlin { compilerOptions { jvmTarget.set(org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17) } }

dependencies {
    implementation(platform("androidx.compose:compose-bom:2025.10.01"))
    implementation("androidx.compose.material3:material3")
    implementation("androidx.activity:activity-compose:1.11.0")
    implementation("androidx.core:core-ktx:1.17.0")
    implementation("androidx.core:core-remoteviews:1.1.0")
    implementation("com.alphacephei:vosk-android:0.3.75") // çevrimdışı konuşma tanıma
    implementation("com.google.mlkit:text-recognition:16.0.1") // çevrimdışı resimden yazı okuma

    testImplementation("junit:junit:4.13.2")
    testImplementation("org.robolectric:robolectric:4.16.1")
}
