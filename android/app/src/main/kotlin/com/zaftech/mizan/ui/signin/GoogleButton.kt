package com.zaftech.mizan.ui.signin

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R

/** Google sets these colours, spaces and the logo (developers.google.com/identity/branding-guidelines). */
@Composable
fun GoogleButton(text: String, onClick: () -> Unit, modifier: Modifier = Modifier, enabled: Boolean = true) {
    val dark = isSystemInDarkTheme()
    val fill = if (dark) Color(0xFF131314) else Color(0xFFFFFFFF)
    val ink = if (dark) Color(0xFFE3E3E3) else Color(0xFF1F1F1F)
    OutlinedButton(
        onClick,
        modifier.heightIn(min = 48.dp),
        enabled = enabled,
        shape = MaterialTheme.shapes.small,
        colors = ButtonDefaults.outlinedButtonColors(
            containerColor = fill,
            contentColor = ink,
            disabledContainerColor = fill,
        ),
        border = BorderStroke(1.dp, if (dark) Color(0xFF8E918F) else Color(0xFF747775)),
        contentPadding = PaddingValues(horizontal = 12.dp),
    ) {
        Image(painterResource(R.drawable.google_logo), contentDescription = null, Modifier.size(20.dp))
        Spacer(Modifier.width(10.dp))
        Text(text)
    }
}
