package com.zaftech.mizan.ui.more

/** What a search looks through: the [name] of a page counts for more than its other [words]. */
data class Searched<T>(val page: T, val name: String, val words: String)

/**
 * The pages that every word of [query] fits, the best first.
 * Typing errors and missing letters are only forgiven when nothing fits as it is written.
 */
fun <T> search(query: String, pages: List<Searched<T>>): List<T> {
    val typed = query.words()
    if (typed.isEmpty()) return emptyList()
    return listOf(::written, ::guessed).firstNotNullOfOrNull { fit ->
        pages.mapNotNull { page -> page.distance(typed, fit)?.let { page.page to it } }.sortedBy { it.second }.map { it.first }.ifEmpty { null }
    }.orEmpty()
}

private fun Searched<*>.distance(typed: List<String>, fit: (String, String) -> Int?): Int? {
    val names = name.words()
    val others = words.words()
    return typed.sumOf { word ->
        val inName = names.mapNotNull { fit(word, it) }.minOrNull()?.times(2)
        val inOthers = others.mapNotNull { fit(word, it) }.minOrNull()?.times(2)?.plus(1)
        listOfNotNull(inName, inOthers).minOrNull() ?: return null
    }
}

private fun String.words() = lowercase().split(notWords).filter { it.isNotEmpty() }

private val notWords = Regex("[^\\p{L}\\p{N}]+")

private fun written(typed: String, word: String): Int? = when {
    word == typed -> 0
    word.startsWith(typed) -> 1
    typed.length >= 3 && typed in word -> 2
    else -> null
}

private fun guessed(typed: String, word: String): Int? {
    written(typed, word)?.let { return it }
    val errors = errorsIn(typed, word)
    return when {
        typed.length >= 4 && errors <= if (typed.length < 8) 1 else 2 -> 2 + errors
        typed.length >= 3 && typed.first() == word.first() && typed.skips(word) -> 5
        else -> null
    }
}

/** Whether [word] has all the letters in this order, with others between. */
private fun String.skips(word: String): Boolean {
    var next = 0
    for (letter in word) if (next < length && this[next] == letter) next++
    return next == length
}

/** How many letters are wrong, missing, too many or swapped in [typed], as the beginning of [word]. */
private fun errorsIn(typed: String, word: String): Int {
    var beforeLast = IntArray(0)
    var last = IntArray(word.length + 1) { it }
    typed.forEachIndexed { row, letter ->
        val line = IntArray(word.length + 1)
        line[0] = row + 1
        word.forEachIndexed { column, other ->
            line[column + 1] = minOf(last[column + 1] + 1, line[column] + 1, last[column] + if (letter == other) 0 else 1)
            if (row > 0 && column > 0 && letter == word[column - 1] && typed[row - 1] == other) {
                line[column + 1] = minOf(line[column + 1], beforeLast[column - 1] + 1)
            }
        }
        beforeLast = last
        last = line
    }
    return last.min()
}
