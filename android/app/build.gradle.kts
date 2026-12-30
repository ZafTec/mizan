plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
}

// The app ships with the rest of Mizan, so it carries the same version.
val mizanVersion = providers.fileContents(rootProject.layout.projectDirectory.file("../version.txt")).asText.get().trim()
val (major, minor, patch) = mizanVersion.split(".").map(String::toInt)

fun setting(name: String) = "\"${providers.gradleProperty(name).get()}\""
fun origin(name: String) = "\"${providers.gradleProperty(name).get().trimEnd('/')}\""

// Google Play takes only signed bundles. Without a keystore a release build stays unsigned.
val keystore = providers.environmentVariable("MIZAN_KEYSTORE").orNull

android {
    namespace = "com.zaftech.mizan"
    compileSdk {
        version = release(37) { minorApiLevel = 1 }
    }
    buildToolsVersion = "37.0.0"

    defaultConfig {
        // Fixed: the backend registers the redirect com.zaftech.mizan:/oauth2redirect.
        applicationId = "com.zaftech.mizan"
        minSdk = 28
        targetSdk = 37
        versionCode = major * 10_000 + minor * 100 + patch
        versionName = mizanVersion

        buildConfigField("String", "FIREBASE_PROJECT_ID", setting("mizan.firebaseProjectId"))
        buildConfigField("String", "FIREBASE_APP_ID", setting("mizan.firebaseAppId"))
        buildConfigField("String", "FIREBASE_API_KEY", setting("mizan.firebaseApiKey"))
        buildConfigField("String", "FIREBASE_SENDER_ID", setting("mizan.firebaseSenderId"))
    }

    signingConfigs {
        if (keystore != null) {
            create("release") {
                storeFile = file(keystore)
                storePassword = providers.environmentVariable("MIZAN_KEYSTORE_PASSWORD").get()
                keyAlias = providers.environmentVariable("MIZAN_KEY_ALIAS").get()
                keyPassword = providers.environmentVariable("MIZAN_KEY_PASSWORD").get()
            }
        }
    }

    buildTypes {
        debug {
            buildConfigField("String", "PUBLIC_ORIGIN", origin("mizan.debugUrl"))
            buildConfigField("String", "API_ORIGIN", origin("mizan.debugApiUrl"))
        }
        release {
            buildConfigField("String", "PUBLIC_ORIGIN", origin("mizan.releaseUrl"))
            buildConfigField("String", "API_ORIGIN", origin("mizan.releaseApiUrl"))
            signingConfig = signingConfigs.findByName("release")
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"))
        }
    }

    buildFeatures {
        compose = true
        buildConfig = true
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    testOptions.unitTests.isIncludeAndroidResources = true

    lint {
        warningsAsErrors = true
        abortOnError = true
        // Version bumps are Dependabot's job and must not fail a build.
        disable += setOf("GradleDependency", "NewerVersionAvailable", "AndroidGradlePluginVersion")
    }
}

dependencies {
    implementation(platform(libs.compose.bom))
    implementation(libs.compose.material3)
    implementation(libs.compose.ui)
    implementation(libs.activity.compose)
    implementation(libs.app.update)
    implementation(libs.browser)
    implementation(libs.core.ktx)
    implementation(libs.credentials)
    implementation(libs.credentials.play.services)
    implementation(libs.google.id)
    implementation(libs.lifecycle.runtime.compose)
    implementation(libs.lifecycle.viewmodel.compose)
    implementation(libs.lifecycle.viewmodel.navigation3)
    implementation(libs.navigation3.runtime)
    implementation(libs.navigation3.ui)
    implementation(libs.coroutines.android)
    implementation(libs.coroutines.play.services)
    implementation(libs.firebase.messaging)
    implementation(libs.serialization.json)
    implementation(libs.okhttp)

    // Google Play's libraries bring a version from before activity results.
    constraints { implementation(libs.fragment) }

    debugImplementation(libs.compose.ui.test.manifest)

    testImplementation(platform(libs.compose.bom))
    testImplementation(libs.compose.ui.test.junit4)
    testImplementation(libs.junit)
    testImplementation(libs.mockwebserver)
    testImplementation(libs.robolectric)
}
