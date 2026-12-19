using System;
using System.Drawing;
using System.Windows.Forms;

namespace GateHelper.LogValidator.UI
{
    /// <summary>
    /// [4차 구조 분리] LogValidatorForm과 LogScenarioForm의 우측 슬라이드 액션 패널 토글/애니메이션 공용 헬퍼.
    /// </summary>
    public sealed class SidePanelAnimator : IDisposable
    {
        private readonly Form _owner;
        private readonly Panel _targetPanel;
        private readonly Button _toggleButton;
        private readonly int _expandedWidth;
        private Timer _animTimer;
        private bool _isVisible;
        private bool _isAnimating;
        private bool _disposed;

        public SidePanelAnimator(Form owner, Control hostContainer, Panel targetPanel, int expandedWidth, bool startExpanded = true)
        {
            _owner = owner;
            _targetPanel = targetPanel;
            _expandedWidth = expandedWidth;

            _toggleButton = new Button
            {
                Text = startExpanded ? "〉" : "〈",
                Font = new Font("Malgun Gothic", 8f, FontStyle.Bold),
                Size = new Size(16, 80),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(70, 100, 160),
                ForeColor = Color.White,
                Cursor = Cursors.Hand,
                Dock = DockStyle.Right
            };
            _toggleButton.FlatAppearance.BorderSize = 0;
            _toggleButton.Click += (s, e) => Toggle();

            hostContainer.Controls.Add(_toggleButton);
            _toggleButton.BringToFront();

            _isVisible = startExpanded;
            _targetPanel.Visible = startExpanded;
            _targetPanel.Width = startExpanded ? expandedWidth : 0;
        }

        public void Toggle()
        {
            if (_disposed || _isAnimating || _owner.IsDisposed || _targetPanel.IsDisposed) return;
            _isAnimating = true;

            _isVisible = !_isVisible;
            _toggleButton.Text = _isVisible ? "〉" : "〈";

            if (_isVisible)
            {
                _targetPanel.Width = 0;
                _targetPanel.Visible = true;
                Animate(opening: true);
            }
            else
            {
                Animate(opening: false);
            }
        }

        private void Animate(bool opening)
        {
            const int STEP = 15;
            const int INTERVAL = 10;

            _animTimer?.Stop();
            _animTimer?.Dispose();
            _animTimer = new Timer { Interval = INTERVAL };
            _animTimer.Tick += (s, e) =>
            {
                if (_disposed || _owner.IsDisposed || _targetPanel.IsDisposed)
                {
                    StopTimer();
                    _isAnimating = false;
                    return;
                }

                if (opening)
                {
                    int next = _targetPanel.Width + STEP;
                    if (next >= _expandedWidth)
                    {
                        _targetPanel.Width = _expandedWidth;
                        StopTimer();
                        _isAnimating = false;
                    }
                    else
                    {
                        _targetPanel.Width = next;
                    }
                }
                else
                {
                    int next = _targetPanel.Width - STEP;
                    if (next <= 0)
                    {
                        _targetPanel.Width = 0;
                        _targetPanel.Visible = false;
                        StopTimer();
                        _isAnimating = false;
                    }
                    else
                    {
                        _targetPanel.Width = next;
                    }
                }
            };
            _animTimer.Start();
        }

        private void StopTimer()
        {
            _animTimer?.Stop();
            _animTimer?.Dispose();
            _animTimer = null;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            StopTimer();
        }
    }
}
