plugins {
    id("com.android.application")
    // The Flutter Gradle Plugin must be applied after the Android and Kotlin Gradle plugins.
    id("dev.flutter.flutter-gradle-plugin")
}

// Firebase (P4 C5, D10): the Google Services plugin runs only for flavors that
// have android/app/src/<flavor>/google-services.json. Without the file the
// flavor still builds; the app then starts without push (NoopPushMessaging).
val appFlavors = listOf("dev", "staging", "prod")
val firebaseFlavors = appFlavors.filter { file("src/$it/google-services.json").exists() }
if (firebaseFlavors.isNotEmpty()) {
    apply(plugin = "com.google.gms.google-services")
    // e.g. processStagingDebugGoogleServices: skipped when staging has no file.
    tasks.configureEach {
        if (name.startsWith("process") && name.endsWith("GoogleServices")) {
            val flavor = appFlavors.firstOrNull {
                name.startsWith("process${it.replaceFirstChar(Char::uppercase)}")
            }
            enabled = flavor == null || flavor in firebaseFlavors
        }
    }
}

android {
    // Provisional id (Task Spec P0.9, open question Q-A): permanent once published.
    namespace = "com.zebda.app"
    // flutter_local_notifications 23 and androidx.core 1.19 need API 37 to compile
    // against (P4 C5); targetSdk is unchanged.
    compileSdk = maxOf(flutter.compileSdkVersion, 37)
    ndkVersion = flutter.ndkVersion

    compileOptions {
        // flutter_local_notifications needs core library desugaring (P4 C5).
        isCoreLibraryDesugaringEnabled = true
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    defaultConfig {
        applicationId = "com.zebda.app"
        // NFR-20: Android 8.0 (API 26) and later.
        minSdk = 26
        targetSdk = flutter.targetSdkVersion
        versionCode = flutter.versionCode
        versionName = flutter.versionName
    }

    // AGP 9 disables resValue() by default; the flavors use it for the launcher label.
    buildFeatures {
        resValues = true
    }

    flavorDimensions += "env"
    productFlavors {
        create("dev") {
            dimension = "env"
            applicationIdSuffix = ".dev"
            resValue("string", "app_name", "زبدة الهانم")
        }
        create("staging") {
            dimension = "env"
            applicationIdSuffix = ".staging"
            resValue("string", "app_name", "زبدة الهانم تجريبي")
        }
        create("prod") {
            dimension = "env"
            resValue("string", "app_name", "زبدة الهانم")
        }
    }

    buildTypes {
        release {
            // TODO(P7): release signing config. Debug keys keep `flutter run --release` working.
            signingConfig = signingConfigs.getByName("debug")
        }
    }
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

flutter {
    source = "../.."
}

dependencies {
    coreLibraryDesugaring("com.android.tools:desugar_jdk_libs:2.1.5")
}
