package fun.meulab.lab;

import android.content.Context;
import android.graphics.*;
import android.util.AttributeSet;
import android.view.MotionEvent;
import android.view.View;

public class Board extends View {
    private final Paint paint = new Paint();
    private final Path path = new Path();
    private float x = 10, y = 20;
    private int w, h;

    public Board(Context c, AttributeSet a) { super(c, a); paint.setTextSize(20); }

    @Override protected void onSizeChanged(int nw, int nh, int ow, int oh) { w = nw; h = nh; }

    @Override protected void onDraw(Canvas canvas) {
        canvas.drawColor(Color.WHITE);
        paint.setColor(Color.RED);
        paint.setStyle(Paint.Style.FILL);
        canvas.drawRect(0, 0, w / 2f, h, paint);
        canvas.drawCircle(x, y, 5, paint);
        canvas.save();
        canvas.translate(100, 50);
        canvas.scale(2, 2);
        canvas.drawRect(new Rect(0, 0, 10, 5), paint);
        canvas.rotate(90);
        canvas.drawText("girado", 1, 0, paint);
        canvas.drawRect(0, 0, 4, 2, paint);
        canvas.restore();
        paint.setStyle(Paint.Style.STROKE);
        paint.setStrokeWidth(3);
        canvas.drawLine(0, 0, getWidth(), getHeight(), paint);
        path.reset(); path.moveTo(0, 0); path.lineTo(10, 0); path.lineTo(10, 10); path.close();
        canvas.drawPath(path, paint);
        canvas.drawBitmap(BitmapFactory.decodeResource(getResources(), R.drawable.dot), 30, 40, null);
        canvas.drawRoundRect(new RectF(1, 2, 21, 12), 4, 4, paint);
    }

    @Override public boolean onTouchEvent(MotionEvent e) {
        x = e.getX(); y = e.getY();
        invalidate();
        return true;
    }
}
