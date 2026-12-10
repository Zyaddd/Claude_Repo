package com.hieroglyphlens.app

import android.Manifest
import android.app.AlertDialog
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.os.Bundle
import android.view.Gravity
import android.view.MotionEvent
import android.view.ScaleGestureDetector
import android.view.View
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.camera.core.Camera
import androidx.camera.core.CameraSelector
import androidx.camera.core.FocusMeteringAction
import androidx.camera.core.ImageCapture
import androidx.camera.core.ImageCaptureException
import androidx.camera.core.ImageProxy
import androidx.camera.core.Preview
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.core.content.ContextCompat
import androidx.lifecycle.lifecycleScope
import com.hieroglyphlens.app.Ui.chip
import com.hieroglyphlens.app.Ui.dpi
import com.hieroglyphlens.app.Ui.margins
import com.hieroglyphlens.app.Ui.text
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** Start screen: live camera. Frame the wall, tap the shutter, and the reading opens over the photo. */
class CameraActivity : ComponentActivity() {

    private lateinit var prefs: Prefs
    private lateinit var store: Store
    private lateinit var preview: PreviewView
    private lateinit var siteChip: android.widget.TextView
    private lateinit var shutter: View
    private lateinit var message: android.widget.TextView
    private var camera: Camera? = null
    private var capture: ImageCapture? = null
    private var busy = false

    private val askCamera = registerForActivityResult(ActivityResultContracts.RequestPermission()) { ok ->
        if (ok) startCamera() else showMessage("Camera permission is off. You can still read photos from your gallery.")
    }

    private val pickPhoto = registerForActivityResult(ActivityResultContracts.PickVisualMedia()) { uri ->
        if (uri != null) save { store.create(this, uri, Sites.hint(prefs.site)) }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        prefs = Prefs(this)
        store = Store(this)

        preview = PreviewView(this).apply {
            scaleType = PreviewView.ScaleType.FIT_CENTER
            implementationMode = PreviewView.ImplementationMode.COMPATIBLE
        }

        message = text("", 15f, Ui.SAND).apply {
            gravity = Gravity.CENTER
            setPadding(dpi(24), dpi(14), dpi(24), dpi(14))
            background = Ui.rounded(Color.argb(200, 16, 26, 44), dpi(14).toFloat())
            visibility = View.GONE
        }

        val top = LinearLayout(this).apply {
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dpi(14), dpi(12), dpi(10), dpi(12))
            setBackgroundColor(Color.argb(150, 16, 26, 44))
            addView(text("Hieroglyph Lens", 19f, Ui.GOLD, bold = true), LinearLayout.LayoutParams(0, -2, 1f))
            addView(chip("Guide") { startActivity(Intent(this@CameraActivity, GuideActivity::class.java)) })
            addView(chip("History") { startActivity(Intent(this@CameraActivity, HistoryActivity::class.java)) }.margins(this@CameraActivity, l = 6))
            addView(chip("⚙") { startActivity(Intent(this@CameraActivity, SettingsActivity::class.java)) }.margins(this@CameraActivity, l = 6))
        }

        siteChip = chip("") { chooseSite() }
        updateSite()

        shutter = View(this).apply {
            background = GradientDrawable().apply {
                shape = GradientDrawable.OVAL
                setColor(Ui.SAND)
                setStroke(dpi(5), Ui.GOLD)
            }
            contentDescription = "Read this wall"
            setOnClickListener { takePhoto() }
        }
        val gallery = chip("Gallery") { pickPhoto.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly)) }
        val hint = text("Fill the frame with the signs · pinch to zoom · tap to focus", 12f, Ui.SAND).apply { gravity = Gravity.CENTER }

        val controls = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            setPadding(dpi(14), dpi(10), dpi(14), dpi(22))
            setBackgroundColor(Color.argb(150, 16, 26, 44))
            addView(hint)
            addView(LinearLayout(this@CameraActivity).apply {
                gravity = Gravity.CENTER_VERTICAL
                addView(FrameLayout(this@CameraActivity).apply { addView(gallery, FrameLayout.LayoutParams(-2, -2, Gravity.START or Gravity.CENTER_VERTICAL)) }, LinearLayout.LayoutParams(0, -2, 1f))
                addView(shutter, LinearLayout.LayoutParams(dpi(76), dpi(76)))
                addView(FrameLayout(this@CameraActivity).apply { addView(siteChip, FrameLayout.LayoutParams(-2, -2, Gravity.END or Gravity.CENTER_VERTICAL)) }, LinearLayout.LayoutParams(0, -2, 1f))
            }.apply { margins(this@CameraActivity, t = 12) }, LinearLayout.LayoutParams(-1, -2))
        }

        setContentView(FrameLayout(this).apply {
            setBackgroundColor(Color.BLACK)
            addView(preview, FrameLayout.LayoutParams(-1, -1))
            addView(top, FrameLayout.LayoutParams(-1, -2, Gravity.TOP))
            addView(message, FrameLayout.LayoutParams(-2, -2, Gravity.CENTER).apply { setMargins(dpi(24), 0, dpi(24), 0) })
            addView(controls, FrameLayout.LayoutParams(-1, -2, Gravity.BOTTOM))
        })

        setupGestures()
        if (ContextCompat.checkSelfPermission(this, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) startCamera()
        else askCamera.launch(Manifest.permission.CAMERA)

        if (prefs.apiKey.isBlank() && savedInstanceState == null) {
            AlertDialog.Builder(this, android.R.style.Theme_Material_Dialog_Alert)
                .setTitle("Welcome")
                .setMessage("Hieroglyph Lens reads walls with Claude. Add your Claude API key in Settings to start. " +
                    "You can take photos now and read them later.")
                .setPositiveButton("Settings") { _, _ -> startActivity(Intent(this, SettingsActivity::class.java)) }
                .setNegativeButton("Later", null)
                .show()
        }
    }

    private fun updateSite() {
        siteChip.text = if (prefs.site == 0) "📍 Site" else "📍 " + Sites.ALL[prefs.site].substringBefore(" (")
    }

    private fun chooseSite() {
        AlertDialog.Builder(this, android.R.style.Theme_Material_Dialog_Alert)
            .setTitle("Where are you?")
            .setSingleChoiceItems(Sites.ALL.toTypedArray(), prefs.site) { d, which ->
                prefs.site = which
                updateSite()
                d.dismiss()
            }
            .show()
    }

    private fun showMessage(s: String?) {
        message.text = s ?: ""
        message.visibility = if (s == null) View.GONE else View.VISIBLE
    }

    private fun startCamera() {
        val future = ProcessCameraProvider.getInstance(this)
        future.addListener({
            val provider = runCatching { future.get() }.getOrNull() ?: run {
                showMessage("The camera could not start. You can still read photos from your gallery.")
                return@addListener
            }
            val p = Preview.Builder().build().also { it.setSurfaceProvider(preview.surfaceProvider) }
            val c = ImageCapture.Builder()
                .setCaptureMode(ImageCapture.CAPTURE_MODE_MAXIMIZE_QUALITY)
                .build()
            try {
                provider.unbindAll()
                camera = provider.bindToLifecycle(this, CameraSelector.DEFAULT_BACK_CAMERA, p, c)
                capture = c
                showMessage(null)
            } catch (e: Exception) {
                showMessage("The camera could not start. You can still read photos from your gallery.")
            }
        }, ContextCompat.getMainExecutor(this))
    }

    private fun setupGestures() {
        val zoom = ScaleGestureDetector(this, object : ScaleGestureDetector.SimpleOnScaleGestureListener() {
            override fun onScale(d: ScaleGestureDetector): Boolean {
                val cam = camera ?: return true
                val now = cam.cameraInfo.zoomState.value?.zoomRatio ?: 1f
                cam.cameraControl.setZoomRatio(now * d.scaleFactor)
                return true
            }
        })
        preview.setOnTouchListener { v, e ->
            zoom.onTouchEvent(e)
            if (e.action == MotionEvent.ACTION_UP && !zoom.isInProgress && e.eventTime - e.downTime < 250) {
                val point = preview.meteringPointFactory.createPoint(e.x, e.y)
                camera?.cameraControl?.startFocusAndMetering(FocusMeteringAction.Builder(point).build())
                v.performClick()
            }
            true
        }
    }

    private fun takePhoto() {
        val c = capture ?: run {
            Toast.makeText(this, "The camera isn't ready.", Toast.LENGTH_SHORT).show()
            return
        }
        if (busy) return
        busy = true
        shutter.animate().scaleX(0.85f).scaleY(0.85f).setDuration(90).withEndAction {
            shutter.animate().scaleX(1f).scaleY(1f).setDuration(120).start()
        }.start()
        c.takePicture(ContextCompat.getMainExecutor(this), object : ImageCapture.OnImageCapturedCallback() {
            override fun onCaptureSuccess(image: ImageProxy) {
                val rotation = image.imageInfo.rotationDegrees
                val raw = try { image.toBitmap() } finally { image.close() }
                busy = false
                save { store.create(Store.rotate(raw, rotation), Sites.hint(prefs.site)) }
            }

            override fun onError(e: ImageCaptureException) {
                busy = false
                Toast.makeText(this@CameraActivity, "Couldn't take the photo: ${e.message}", Toast.LENGTH_LONG).show()
            }
        })
    }

    /** Saves the photo off the main thread, starts reading it and opens the reading screen. */
    private fun save(make: () -> Entry) {
        showMessage("Saving photo…")
        lifecycleScope.launch {
            val entry = runCatching { withContext(Dispatchers.IO) { make() } }
            showMessage(null)
            entry.onSuccess { ReadingActivity.open(this@CameraActivity, it.id, start = prefs.apiKey.isNotBlank()) }
                .onFailure { Toast.makeText(this@CameraActivity, it.message ?: "Couldn't save the photo.", Toast.LENGTH_LONG).show() }
        }
    }

    override fun onResume() {
        super.onResume()
        updateSite()
    }
}
