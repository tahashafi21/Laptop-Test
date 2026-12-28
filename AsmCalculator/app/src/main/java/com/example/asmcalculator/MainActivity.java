package com.example.asmcalculator;

import android.app.Activity;
import android.os.Bundle;
import android.graphics.Color;
import android.graphics.Typeface;
import android.view.Gravity;
import android.widget.Button;
import android.widget.GridLayout;
import android.widget.LinearLayout;
import android.widget.TextView;
import java.util.Locale;

public class MainActivity extends Activity {
    static { System.loadLibrary("asmcalc"); }
    private native double nativeCalculate(double a, double b, int op);

    private TextView display;
    private String current = "0";
    private double stored = 0;
    private int pending = -1;
    private boolean fresh = true;

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        getWindow().setStatusBarColor(Color.rgb(15, 17, 22));
        getWindow().setNavigationBarColor(Color.rgb(15, 17, 22));

        LinearLayout page = new LinearLayout(this);
        page.setOrientation(LinearLayout.VERTICAL);
        page.setPadding(dp(18), dp(28), dp(18), dp(18));
        page.setBackgroundColor(Color.rgb(15, 17, 22));

        TextView heading = new TextView(this);
        heading.setText("ASSEMBLY CALCULATOR");
        heading.setTextColor(Color.rgb(145, 153, 170));
        heading.setTextSize(13);
        heading.setLetterSpacing(0.12f);
        page.addView(heading);

        display = new TextView(this);
        display.setText("0");
        display.setTextColor(Color.WHITE);
        display.setTextSize(48);
        display.setTypeface(Typeface.create("sans-serif-light", Typeface.NORMAL));
        display.setGravity(Gravity.CENTER_VERTICAL | Gravity.END);
        display.setSingleLine(true);
        display.setPadding(0, dp(18), 0, dp(22));
        page.addView(display, new LinearLayout.LayoutParams(-1, 0, 1));

        String[][] keys = {
            {"AC", "±", "%", "÷"},
            {"7", "8", "9", "×"},
            {"4", "5", "6", "−"},
            {"1", "2", "3", "+"},
            {"0", ".", "⌫", "="}
        };
        GridLayout grid = new GridLayout(this);
        grid.setColumnCount(4);
        grid.setRowCount(5);
        for (String[] row : keys) for (String key : row) {
            Button b = new Button(this);
            b.setText(key);
            b.setTextSize(21);
            b.setAllCaps(false);
            b.setTextColor(Color.WHITE);
            b.setBackgroundTintList(android.content.res.ColorStateList.valueOf(
                isOperator(key) ? Color.rgb(45, 115, 93) :
                (key.equals("AC") || key.equals("±") || key.equals("%") || key.equals("⌫")
                    ? Color.rgb(54, 59, 70) : Color.rgb(31, 35, 44))));
            GridLayout.LayoutParams lp = new GridLayout.LayoutParams();
            lp.width = 0; lp.height = dp(66);
            lp.columnSpec = GridLayout.spec(GridLayout.UNDEFINED, 1f);
            lp.setMargins(dp(4), dp(4), dp(4), dp(4));
            grid.addView(b, lp);
            b.setOnClickListener(v -> press(key));
        }
        page.addView(grid);
        setContentView(page);
    }

    private boolean isOperator(String s) {
        return s.equals("÷") || s.equals("×") || s.equals("−") || s.equals("+") || s.equals("=");
    }

    private void press(String key) {
        try {
            if (key.matches("[0-9]")) {
                if (fresh || current.equals("0")) current = key;
                else if (current.length() < 15) current += key;
                fresh = false;
            } else if (key.equals(".")) {
                if (fresh) { current = "0."; fresh = false; }
                else if (!current.contains(".")) current += ".";
            } else if (key.equals("AC")) {
                current = "0"; stored = 0; pending = -1; fresh = true;
            } else if (key.equals("⌫")) {
                if (!fresh && current.length() > 1) current = current.substring(0, current.length()-1);
                else current = "0";
            } else if (key.equals("±")) {
                if (!current.equals("0")) current = current.startsWith("-") ? current.substring(1) : "-" + current;
            } else if (key.equals("%")) {
                current = format(Double.parseDouble(current) / 100.0);
            } else if (isOperator(key) && !key.equals("=")) {
                stored = Double.parseDouble(current);
                pending = key.equals("+") ? 0 : key.equals("−") ? 1 : key.equals("×") ? 2 : 3;
                fresh = true;
            } else if (key.equals("=") && pending >= 0) {
                double rhs = Double.parseDouble(current);
                if (pending == 3 && rhs == 0) {
                    current = "Cannot divide by zero"; pending = -1; fresh = true;
                    display.setText(current); return;
                }
                current = format(nativeCalculate(stored, rhs, pending));
                pending = -1; fresh = true;
            }
            display.setText(current);
        } catch (Exception ex) {
            current = "Error"; display.setText(current); fresh = true; pending = -1;
        }
    }

    private String format(double value) {
        if (Double.isNaN(value) || Double.isInfinite(value)) return "Error";
        if (value == Math.rint(value) && Math.abs(value) < 1e15) return String.format(Locale.US, "%.0f", value);
        return String.format(Locale.US, "%.8f", value).replaceAll("0+$", "").replaceAll("\\.$", "");
    }
    private int dp(int v) { return (int)(v * getResources().getDisplayMetrics().density + 0.5f); }
}
