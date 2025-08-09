using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

namespace Luxcinder.Content.Menu
{
    public class LogoTransitionSystem
    {
        private readonly Asset<Texture2D>[] _textures;
        private int _currentIndex;
        private int _nextIndex;
        private float _transitionProgress;
        private readonly float _transitionDuration;
        private float _staticTimer;

        public LogoTransitionSystem(Asset<Texture2D>[] textures, float transitionDuration)
        {
            _textures = textures;
            _transitionDuration = transitionDuration;
            _currentIndex = 0;
            _nextIndex = 1;
        }

        public Asset<Texture2D> CurrentLogo => _textures[_currentIndex];

        public void Update()
        {
            if (_staticTimer > 0f)
            {
                _staticTimer -= 1f / 60f;
                return;
            }

            _transitionProgress += 1f / _transitionDuration;
            if (_transitionProgress >= 1f)
            {
                _currentIndex = _nextIndex;
                _nextIndex = (_nextIndex + 1) % _textures.Length;
                _transitionProgress = 0f;
                _staticTimer = 8f;
            }
        }

        public void Draw(SpriteBatch spriteBatch, Vector2 center, float rotation, float scale, Color color)
        {
            var currentTexture = _textures[_currentIndex].Value;
            var nextTexture = _textures[_nextIndex].Value;
            var origin = new Vector2(currentTexture.Width / 2f, currentTexture.Height / 2f);

            spriteBatch.Draw(currentTexture, center, null, 
                color * (1f - _transitionProgress), rotation, origin, scale, SpriteEffects.None, 0f);
                
            spriteBatch.Draw(nextTexture, center, null, 
                color * _transitionProgress, rotation, origin, scale, SpriteEffects.None, 0f);
        }
    }
}