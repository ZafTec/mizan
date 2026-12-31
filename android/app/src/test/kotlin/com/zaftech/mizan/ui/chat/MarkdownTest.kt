package com.zaftech.mizan.ui.chat

import org.junit.Assert.assertEquals
import org.junit.Test

class MarkdownTest {
    @Test fun `an answer is read as its blocks`() {
        val cases = mapOf(
            "One\ntwo\n\nThree" to listOf(Block.Paragraph("One\ntwo"), Block.Paragraph("Three")),
            "## Dinner ##\n- Shiro\n  1. Injera\n     fresh" to
                listOf(Block.Heading("Dinner"), Block.Item("•", "Shiro", 0), Block.Item("1.", "Injera\nfresh", 1)),
            "| Food | g |\n|---|--:|\n| Egg | 50 |\n| Rice |" to
                listOf(Block.Table(listOf(listOf("Food", "g"), listOf("Egg", "50"), listOf("Rice", "")))),
            "```\n- not a list\n```\n---\n> said" to listOf(Block.Code("- not a list"), Block.Line, Block.Quote("said")),
            // Cut off before the code ended.
            "```\nhalf" to listOf(Block.Code("half")),
            "3 | 4 is no table" to listOf(Block.Paragraph("3 | 4 is no table")),
        )
        cases.forEach { (markdown, blocks) -> assertEquals(markdown, blocks, readBlocks(markdown)) }
    }

    @Test fun `marks and links are read, and other signs stay`() {
        val cases = mapOf(
            "**Eat *more* now**" to listOf(
                Span("Eat ", setOf(Mark.Bold)), Span("more", setOf(Mark.Bold, Mark.Italic)), Span(" now", setOf(Mark.Bold)),
            ),
            "2 * 3 * 4 and snake_case_name" to listOf(Span("2 * 3 * 4 and snake_case_name")),
            "`**x**` ~~old~~" to listOf(Span("**x**", setOf(Mark.Code)), Span(" "), Span("old", setOf(Mark.Struck))),
            "![Eggs](https://a.example/e.png)" to listOf(Span("Eggs", link = "https://a.example/e.png")),
            "[Tap](javascript:alert)" to listOf(Span("[Tap](javascript:alert)")),
            "\\*kept\\*" to listOf(Span("*"), Span("kept"), Span("*")),
        )
        cases.forEach { (text, spans) -> assertEquals(text, spans, readSpans(text)) }
    }
}
