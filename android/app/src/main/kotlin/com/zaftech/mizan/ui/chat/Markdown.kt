package com.zaftech.mizan.ui.chat

/** The parts of Markdown that the assistant writes. Anything else stays as it was written. */
sealed interface Block {
    data class Paragraph(val text: String) : Block
    data class Heading(val text: String) : Block

    /** [marker] is a dot or the item's number, and [depth] says how far it is set in. */
    data class Item(val marker: String, val text: String, val depth: Int) : Block
    data class Quote(val text: String) : Block
    data class Code(val text: String) : Block

    /** The first row names the columns. */
    data class Table(val rows: List<List<String>>) : Block
    data object Line : Block
}

private val HeadingLine = Regex("""^\s{0,3}#{1,6}\s+(.+?)\s*#*$""")
private val ItemLine = Regex("""^(\s*)([-*+]|\d{1,3}[.)])\s+(.*)$""")
private val RuleLine = Regex("""^\s{0,3}([-*_])(\s*\1){2,}\s*$""")
private val FenceLine = Regex("""^\s*(```|~~~).*$""")
private val TableRule = Regex("""^\s*\|?\s*:?-+:?\s*(\|\s*:?-+:?\s*)*\|?\s*$""")

fun readBlocks(markdown: String): List<Block> {
    val lines = markdown.lines()
    val blocks = mutableListOf<Block>()
    var at = 0
    while (at < lines.size) {
        val line = lines[at++]
        val item = ItemLine.find(line)
        when {
            line.isBlank() -> Unit
            FenceLine.matches(line) -> {
                val code = lines.drop(at).takeWhile { !FenceLine.matches(it) }
                at += code.size + 1
                blocks += Block.Code(code.joinToString("\n"))
            }
            RuleLine.matches(line) -> blocks += Block.Line
            HeadingLine.matches(line) -> blocks += Block.Heading(HeadingLine.find(line)!!.groupValues[1])
            item != null -> {
                val (indent, marker, text) = item.destructured
                blocks += Block.Item(if (marker[0].isDigit()) marker else "•", text, (indent.length / 2).coerceAtMost(3))
            }
            line.trimStart().startsWith(">") -> blocks += Block.Quote(line.trimStart().removePrefix(">").trim())
            '|' in line && lines.getOrNull(at).orEmpty().let { '|' in it && TableRule.matches(it) } -> {
                val body = lines.drop(at + 1).takeWhile { '|' in it }
                at += 1 + body.size
                val columns = cells(line).size
                blocks += Block.Table(
                    (listOf(line) + body).map { row -> cells(row).let { found -> List(columns) { found.getOrElse(it) { "" } } } },
                )
            }
            else -> {
                // A line that follows straight on belongs to the text above it.
                val above = blocks.lastOrNull().takeIf { at > 1 && lines[at - 2].isNotBlank() }
                when (above) {
                    is Block.Paragraph -> blocks[blocks.lastIndex] = Block.Paragraph(above.text + "\n" + line.trim())
                    is Block.Item -> blocks[blocks.lastIndex] = above.copy(text = above.text + "\n" + line.trim())
                    else -> blocks += Block.Paragraph(line.trim())
                }
            }
        }
    }
    return blocks
}

private fun cells(row: String): List<String> = row.trim().removePrefix("|").removeSuffix("|").split('|').map { it.trim() }

enum class Mark { Bold, Italic, Code, Struck }

/** A stretch of text with the same marks, and the address it leads to if it is a link. */
data class Span(val text: String, val marks: Set<Mark> = emptySet(), val link: String? = null)

/** Code comes first, since nothing inside it is a mark. A picture reads as a link, so nothing is fetched by itself. */
private val Inline = Regex(
    """`([^`]+)`""" +
        """|!?\[([^\]]*)]\((https?://[^\s)]+)[^)]*\)""" +
        """|\*\*(?=\S)(.+?)(?<=\S)\*\*""" +
        """|(?<!\w)__(?=\S)(.+?)(?<=\S)__(?!\w)""" +
        """|~~(?=\S)(.+?)(?<=\S)~~""" +
        """|\*(?=[^\s*])(.+?)(?<=[^\s*])\*""" +
        """|(?<!\w)_(?=[^\s_])(.+?)(?<=[^\s_])_(?!\w)""" +
        """|\\([\\`*_~\[\]#|>.()!+-])""",
)

fun readSpans(text: String, marks: Set<Mark> = emptySet(), link: String? = null): List<Span> {
    val spans = mutableListOf<Span>()
    var from = 0
    for (match in Inline.findAll(text)) {
        if (match.range.first > from) spans += Span(text.substring(from, match.range.first), marks, link)
        from = match.range.last + 1
        val groups = match.groups
        fun inside(group: Int, mark: Mark) = groups[group]?.let { readSpans(it.value, marks + mark, link) }
        spans += groups[1]?.let { listOf(Span(it.value, marks + Mark.Code, link)) }
            ?: groups[3]?.let { address -> readSpans(groups[2]!!.value.ifBlank { address.value }, marks, address.value) }
            ?: inside(4, Mark.Bold)
            ?: inside(5, Mark.Bold)
            ?: inside(6, Mark.Struck)
            ?: inside(7, Mark.Italic)
            ?: inside(8, Mark.Italic)
            ?: listOf(Span(groups[9]!!.value, marks, link))
    }
    if (from < text.length) spans += Span(text.substring(from), marks, link)
    return spans
}
