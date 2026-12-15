import java.net.URI

plugins {
    alias(libs.plugins.application)
    alias(libs.plugins.compose)
    alias(libs.plugins.serialization)
}

fun endpoint(environment: String): String {
    val host = providers.gradleProperty("$environment.merchantHost").orElse("$environment.invalid").get()
    val uri = URI("https://$host/api/")
    require(uri.host == host && uri.rawUserInfo == null) { "Invalid $environment.merchantHost. Use the DNS name only." }
    return "\"$uri\""
}

// Unsigned APK checks use reserved endpoints. Distribution bundles and injected
// signing must be bound to the independently approved environment.
for (environment in listOf("staging", "production")) {
    val variant = environment.replaceFirstChar { it.uppercaseChar() } + "Release"
    val signed = providers.gradleProperty("android.injected.signing.store.file").isPresent
    val configured = providers.gradleProperty("$environment.merchantHost")
    val approved = providers.environmentVariable(environment.uppercase() + "_APPROVED_MERCHANT_HOST")
    val validate = tasks.register("validate${variant}Distribution") {
        inputs.property("configured", configured.orElse(""))
        inputs.property("approved", approved.orElse(""))
        doLast {
            val host = configured.orNull.orEmpty()
            val suffix = host.substringAfterLast('.')
            require(
                host == approved.orNull && host.contains('.') && suffix.matches(Regex("[a-z]{2,63}")) &&
                    suffix !in setOf("invalid", "test", "example", "local", "localhost")
            ) { "Distribution requires an approved $environment merchant host." }
        }
    }
    tasks.configureEach {
        if (name == "bundle$variant" || name == "package${variant}Bundle" || (signed && name == "package$variant")) {
            dependsOn(validate)
        }
    }
}

android {
    namespace = "com.sankrav.retail"
    compileSdk {
        version = release(37) { minorApiLevel = 2 }
    }
    buildToolsVersion = "37.0.0"

    defaultConfig {
        applicationId = "com.sankrav.retail"
        minSdk = 33
        targetSdk = 37
        versionCode = 1
        versionName = "0.1.0"
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
    }

    flavorDimensions += "environment"
    productFlavors {
        create("development") {
            dimension = "environment"
            applicationIdSuffix = ".dev"
            val host = providers.gradleProperty("development.merchantHost").orElse("10.0.2.2").get()
            require(host in setOf("10.0.2.2", "127.0.0.1")) { "Invalid development.merchantHost. Use 10.0.2.2 or 127.0.0.1." }
            val port = providers.gradleProperty("development.merchantPort").orElse("5277").get().toInt()
            require(port in 1..65535) { "Invalid development.merchantPort" }
            buildConfigField("String", "MERCHANT_API", "\"http://$host:$port/api/\"")
        }
        create("staging") {
            dimension = "environment"
            applicationIdSuffix = ".staging"
            buildConfigField("String", "MERCHANT_API", endpoint(name))
        }
        create("production") {
            dimension = "environment"
            buildConfigField("String", "MERCHANT_API", endpoint(name))
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"))
        }
        // The benchmark measures optimized code. The profile variant retains names for ART rule generation.
        for (type in listOf("benchmark", "profile")) {
            create(type) {
                initWith(getByName("release"))
                applicationIdSuffix = ".$type"
                signingConfig = signingConfigs.getByName("debug")
                matchingFallbacks += "release"
                isProfileable = true
                isMinifyEnabled = type == "benchmark"
                isShrinkResources = type == "benchmark"
            }
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_21
        targetCompatibility = JavaVersion.VERSION_21
    }

    buildFeatures {
        compose = true
        buildConfig = true
    }
    lint {
        abortOnError = true
        checkReleaseBuilds = true
        checkTestSources = true
        warningsAsErrors = true
    }
    sourceSets["main"].baselineProfiles.directories += "src/main/generated/baselineProfiles"
    sourceSets["test"].resources.directories += rootDir.resolve("../../../tests/contracts").path
    sourceSets["test"].resources.directories += rootDir.resolve("../verification/fixtures").path
    if (providers.gradleProperty("merchantIntegration").orNull == "true") {
        sourceSets["test"].kotlin.directories += "src/testMerchant/java"
    }
}

androidComponents.beforeVariants { variant ->
    if (variant.buildType in setOf("benchmark", "profile") && variant.flavorName != "development") {
        variant.enable = false
    }
}

kotlin.compilerOptions {
    allWarningsAsErrors = true
}

dependencyLocking {
    lockAllConfigurations()
}

val ktlintTool = configurations.create("ktlintTool")
val detektTool = configurations.create("detektTool")

dependencies {
    implementation(libs.activity)
    constraints {
        implementation(libs.guava.android) {
            because("CameraX pulls in Guava affected by CVE-2026-102554")
        }
    }
    implementation(libs.camera.compose)
    implementation(libs.camera.camera2)
    implementation(libs.camera.lifecycle)
    implementation(libs.zxing)
    implementation(libs.core)
    implementation(libs.viewmodel)
    implementation(libs.lifecycle)
    implementation(libs.window)
    implementation(libs.profile)
    implementation(libs.coroutines)
    implementation(libs.json)
    implementation(libs.retrofit)
    implementation(libs.okhttp)
    implementation(platform(libs.compose.bom))
    implementation(libs.compose.material)
    implementation(libs.compose.adaptive)
    implementation(libs.compose.preview)
    debugImplementation(libs.compose.tooling)
    debugImplementation(libs.compose.test.manifest)

    testImplementation(libs.junit)
    testImplementation(libs.coroutines.test)
    testImplementation(libs.mockwebserver)
    androidTestImplementation(platform(libs.compose.bom))
    androidTestImplementation(libs.compose.test)
    androidTestImplementation(libs.android.junit)
    androidTestImplementation(libs.android.runner)
    ktlintTool(libs.ktlint)
    detektTool(libs.detekt)
}

val generatedSources = listOf("theme/WebTokens.kt", "core/GstStates.kt").map {
    "main/java/com/sankrav/retail/$it"
}
val handwritten = fileTree("src") {
    include("**/*.kt")
    exclude(generatedSources)
} + rootProject.fileTree("benchmark/src") { include("**/*.kt") }

tasks.register<JavaExec>("ktlint") {
    group = "verification"
    classpath = ktlintTool
    mainClass = "com.pinterest.ktlint.Main"
    if (providers.gradleProperty("formatKotlin").isPresent) {
        args("--format")
    }
    workingDir = rootDir
    args("--reporter=plain", "--reporter=checkstyle,output=app/build/reports/ktlint.xml", "app/src/**/*.kt", "benchmark/src/**/*.kt")
    args(generatedSources.map { "!app/src/$it" })
    doFirst {
        check(!handwritten.isEmpty) { "No Kotlin sources for ktlint" }
    }
}

tasks.register<JavaExec>("detekt") {
    group = "verification"
    classpath = detektTool
    mainClass = "io.gitlab.arturbosch.detekt.cli.Main"
    args(
        "--config", "../detekt.yml",
        "--input", handwritten.files.joinToString(",") { it.absolutePath },
        "--report", "xml:build/reports/detekt.xml",
        "--report", "txt:build/reports/detekt.txt",
    )
    doFirst {
        check(!handwritten.isEmpty) { "No Kotlin sources for detekt" }
    }
}

tasks.named("check") {
    dependsOn("ktlint", "detekt")
}
