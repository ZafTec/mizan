package com.zaftech.mizan.ui.chat

import androidx.compose.foundation.background
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.LinkAnnotation
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.TextLinkStyles
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.text.withLink
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Rule

@Composable
fun ReplyText(markdown: String, modifier: Modifier = Modifier) {
    val blocks = remember(markdown) { readBlocks(markdown) }
    SelectionContainer(modifier) {
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) { blocks.forEach { BlockText(it) } }
    }
}

@Composable
private fun BlockText(block: Block) {
    when (block) {
        is Block.Paragraph -> Text(marked(block.text))
        is Block.Heading -> Text(
            marked(block.text),
            Modifier.padding(top = 4.dp).semantics { heading() },
            fontWeight = FontWeight.SemiBold,
        )
        is Block.Item -> Row(Modifier.padding(start = (block.depth * 16).dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(block.marker, Modifier.widthIn(min = 12.dp))
            Text(marked(block.text), Modifier.weight(1f))
        }
        is Block.Quote -> Text(
            marked(block.text),
            Modifier.padding(start = 12.dp),
            color = MaterialTheme.colorScheme.onSurfaceVariant,
        )
        is Block.Code -> Text(
            block.text,
            Modifier.fillMaxWidth().background(MaterialTheme.colorScheme.surfaceVariant)
                .horizontalScroll(rememberScrollState()).padding(12.dp),
            fontFamily = FontFamily.Monospace,
            style = MaterialTheme.typography.bodyMedium,
        )
        is Block.Table -> TableText(block)
        Block.Line -> Rule()
    }
}

@Composable
private fun TableText(table: Block.Table) {
    Column {
        table.rows.forEachIndexed { index, cells ->
            if (index > 0) HairRule()
            Row(Modifier.fillMaxWidth().padding(vertical = 6.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                cells.forEachIndexed { column, cell ->
                    Text(
                        marked(cell),
                        Modifier.weight(if (column == 0) 1.5f else 1f),
                        fontWeight = if (index == 0) FontWeight.Medium else null,
                        style = MaterialTheme.typography.bodyMedium,
                    )
                }
            }
        }
    }
}

@Composable
private fun marked(text: String): AnnotatedString = remember(text) {
    buildAnnotatedString {
        readSpans(text).forEach { span ->
            withStyle(span.marks.style()) {
                if (span.link == null) append(span.text) else withLink(LinkAnnotation.Url(span.link, LinkLook)) { append(span.text) }
            }
        }
    }
}

private val LinkLook = TextLinkStyles(SpanStyle(textDecoration = TextDecoration.Underline))

private fun Set<Mark>.style() = SpanStyle(
    fontWeight = if (Mark.Bold in this) FontWeight.SemiBold else null,
    fontStyle = if (Mark.Italic in this) FontStyle.Italic else null,
    fontFamily = if (Mark.Code in this) FontFamily.Monospace else null,
    textDecoration = if (Mark.Struck in this) TextDecoration.LineThrough else null,
)
