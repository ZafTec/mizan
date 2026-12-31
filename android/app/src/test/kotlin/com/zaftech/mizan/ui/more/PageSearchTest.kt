package com.zaftech.mizan.ui.more

import org.junit.Assert.assertEquals
import org.junit.Test

class PageSearchTest {
    private val pages = listOf(
        Searched("plans", "Meal plans", "planner diet menu week"),
        Searched("shopping", "Shopping lists", "groceries buy market"),
        Searched("workouts", "Workouts", "training gym exercises"),
        Searched("circle", "Training circle", "friends feed"),
        Searched("trends", "Trends", "progress charts weight"),
        Searched("measurements", "Measurements", "weight body scale"),
        Searched("settings", "Settings", "dark theme password"),
    )

    @Test fun `finds what a person means, the best first`() {
        val cases = mapOf(
            "" to emptyList(),
            " ,." to emptyList(),
            "shop" to listOf("shopping"),
            "LIST shop" to listOf("shopping"),
            "meal menu" to listOf("plans"),
            "meal gym" to emptyList(),
            // The name before another word for it.
            "training" to listOf("circle", "workouts"),
            "weight" to listOf("trends", "measurements"),
            "groc" to listOf("shopping"),
            "assword" to listOf("settings"),
            // Swapped, missing, wrong and too many letters.
            "wieght" to listOf("trends", "measurements"),
            "shoping" to listOf("shopping"),
            "sertings" to listOf("settings"),
            "worrkouts" to listOf("workouts"),
            "mesurments" to listOf("measurements"),
            "wrkt" to listOf("workouts"),
            // Two letters are too few to guess from.
            "wk" to emptyList(),
            "banana" to emptyList(),
        )
        assertEquals(cases, cases.mapValues { (query, _) -> search(query, pages) })
    }
}
