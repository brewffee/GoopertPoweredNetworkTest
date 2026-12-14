using Godot;

namespace gpnt.scripts.player {
    public partial class Portrait: Control {
        private Sprite2D _body;
        private Sprite2D _head;
        private Sprite2D _headHappy;
        
        private Node2D _accessories;
        private Node2D _hatAccessories;
        private Node2D _faceAccessories;
        private Node2D _bodyAccessories;

        private bool _atHappyPos;

        public override void _Ready() {
            _accessories = GetNode<Node2D>("Node2D/Accessories");
            
            _hatAccessories = _accessories.GetNode<Node2D>("HatAccessories");
            _faceAccessories = _accessories.GetNode<Node2D>("FaceAccessories");
            _bodyAccessories = _accessories.GetNode<Node2D>("BodyAccessories");

            _body = GetNode<Sprite2D>("Node2D/Body");
            _head = GetNode<Sprite2D>("Node2D/Head");
            _headHappy = GetNode<Sprite2D>("Node2D/Happy");

            SetAccessories([0, 0, 0], Colors.White);
        }

        public void SetAccessories(Godot.Collections.Array<int> accessoryIds, Color color) {
            SetAccessory(_hatAccessories, accessoryIds[0], color);
            SetAccessory(_faceAccessories, accessoryIds[1], color);
            SetAccessory(_bodyAccessories, accessoryIds[2], color);
        }
        
        private static void SetAccessory(Node2D container, int accessoryId, Color color) {
            int selected = accessoryId - 1;
            
            for (int i = 0; i < container.GetChildCount(); i++) {
                CanvasItem accessory = container.GetChild<CanvasItem>(i);
                
                accessory.Visible = i == selected;
                accessory.Modulate = color;
            }
        }

        public void SetHappy(bool happy) {
            _head.Visible = !happy;
            _headHappy.Visible = happy;
            
            Vector2 pos = _head.GetPosition();
            Vector2 happyPos = _headHappy.GetPosition();
            Vector2 curPos = _accessories.GetPosition();
            
            Vector2 difference = pos - happyPos;
           // debug.Logger.Log($"diff between pos {pos} and happy pos {happyPos} is {difference}");
           
           // rel pos from original pos
           if (_atHappyPos == happy) return;
           _accessories.SetPosition(curPos + (happy ? -difference : difference));
           _atHappyPos = happy;
        }
    }
}
