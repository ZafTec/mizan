package com.zaftech.mizan

import java.io.File
import java.io.FileOutputStream
import java.nio.file.Files
import java.nio.file.StandardCopyOption

/** Writes [text] beside the file first, so that a phone that dies halfway still has the last one whole. */
internal fun File.replaceWith(text: String) {
    val next = File("$path.new")
    FileOutputStream(next).use { out ->
        out.write(text.encodeToByteArray())
        out.fd.sync()
    }
    val _ = Files.move(next.toPath(), toPath(), StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING)
}
