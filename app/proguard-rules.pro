# BeamDrop Continuity Release R8 / ProGuard Rules
# Preserve data/model classes, Room entities/DAOs, and Android HCE/Service components
-keepattributes *Annotation*,Signature,InnerClasses,EnclosingMethod

-keep class com.example.model.** { *; }
-keep class com.example.data.** { *; }
-keep class com.example.hardware.BeamHostApduService { *; }
-keep class * extends androidx.room.RoomDatabase { *; }

-dontwarn javax.annotation.**
-dontwarn org.conscrypt.**
-dontwarn org.bouncycastle.**
-dontwarn org.openjsse.**
