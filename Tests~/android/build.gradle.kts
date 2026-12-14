plugins {
    id("com.android.library") version "8.7.3"
}

android {
    namespace = "com.herald.unity"
    compileSdk = 35
    defaultConfig { minSdk = 26 }
    sourceSets["main"].java.srcDir("../../Plugins/Android")
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    testOptions { unitTests.isReturnDefaultValues = true }
}

// Keep in step with Editor/HeraldAndroidGradle.cs.
dependencies {
    implementation("com.github.Runherald.herald-android:herald-core:0.8.0")
    implementation("com.github.Runherald.herald-android:herald-ui:0.8.0")
    implementation("com.github.Runherald.herald-android:herald-fcm:0.8.0")
    implementation("org.jetbrains.kotlinx:kotlinx-coroutines-android:1.8.1")

    testImplementation("junit:junit:4.13.2")
    testImplementation("org.json:json:20240303")
}
