using Godot;
using gpnt.scripts.player;

namespace gpnt.scripts.ui {
    public partial class Cursor: Node {
        private const string CURSOR_PATH = "res://ui/cursor.png";

        private Image _cursor;
        private ImageTexture _cursorTexture;
        
        private Color _currentColor;

        public override void _Ready() {
            Texture2D texture = GD.Load<Texture2D>(CURSOR_PATH);
            _cursor = texture.GetImage();
            UpdateColor(Gpnt.MENU_COLOR);
        }

        public override void _ExitTree() { 
            Input.SetCustomMouseCursor(null);
        }

        public void UpdateColor(Color color) {
            if (_currentColor == color) return;
            _currentColor = color;
            
            Image image = _cursor.Duplicate() as Image;
            
            // for some reason there is no multiply for images, fun fun fun
            for (int x = 0; x < image!.GetWidth(); x++) {
                for (int y = 0; y < image.GetHeight(); y++) {
                    Color pixel = image.GetPixel(x, y);
                    image.SetPixel(x, y, pixel * color);
                }
            }
            
            _cursorTexture = ImageTexture.CreateFromImage(image);
            Input.SetCustomMouseCursor(_cursorTexture, Input.CursorShape.Arrow, new Vector2(4, 2));
        }
    }
}