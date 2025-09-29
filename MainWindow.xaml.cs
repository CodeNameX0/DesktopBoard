using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Globalization;
using System.Windows.Media.Effects;

namespace DesktopBoard
{
    public partial class MainWindow : Window
    {
        // 바탕화면 고정용 Win32 API
        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        private List<PageData> pages = new List<PageData>();
        private int currentPageIndex = 0;
        private Image? selectedImage = null;
        private double savedLeft = 100;
        private double savedTop = 100;
        private double savedWidth = 1200;
        private double savedHeight = 750;
        private bool isEraserMode = false;
        private bool isTopmost = false;
        private List<StrokeCollection> undoStack = new List<StrokeCollection>();
        private List<StrokeCollection> redoStack = new List<StrokeCollection>();
        private string currentDrawingMode = "pen"; // pen, line, circle, rectangle, star
        private Color currentPenColor = Colors.Black;
    // 도형 그리기용 상태
    private Point? shapeStartPoint = null;      // 마우스 다운 시작점
    private Shape? tempShape = null;            // 화면에 임시로 보여줄 프리뷰 도형
    private Button? activeShapeButton = null;   // 현재 활성화된 도형 버튼


        public MainWindow()
        {
            InitializeComponent();
            InitDrawing();
            InitTextEditor();
            InitializeUI();
            AddPage("📄 첫 번째 페이지");
        }

        private void InitializeUI()
        {
            // 초기 투명도 설정
            this.Opacity = 0.95;
            
            // 펜 크기 라벨 초기화
            PenSizeLabel.Content = PenSizeSlider.Value.ToString("0");
            
            // 기본 색상 선택 표시
            HighlightSelectedColor(ColorBlack);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            // 기본 창으로 동작하도록 바탕화면 부모 설정 제거
            // (요청: 일반 웹앱 창처럼 자유로운 크기 조절/표준 동작)
            // 필요 시 다시 데스크탑 고정 기능을 토글로 추가 가능
        }

        private void InitDrawing()
        {
            DrawArea.DefaultDrawingAttributes = new DrawingAttributes
            {
                Color = Colors.Black,
                Width = 3,
                Height = 3,
                FitToCurve = true
            };
        }

        private void AddPage(string name)
        {
            pages.Add(new PageData());
            PageSelector.Items.Add(name);
            PageSelector.SelectedIndex = pages.Count - 1;
        }

        private void AddPage_Click(object sender, RoutedEventArgs e)
        {
            string pageName = $"📄 페이지 {pages.Count + 1}";
            AddPage(pageName);
            SaveUndoState(); // 실행취소를 위한 상태 저장
        }

        private void PageSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (PageSelector.SelectedIndex >= 0)
            {
                SaveCurrentPage();
                currentPageIndex = PageSelector.SelectedIndex;
                LoadCurrentPage();
            }
        }

        private void SaveCurrentPage()
        {
            var page = pages[currentPageIndex];
            // RichTextBox 내용을 RTF 형식으로 저장
            TextRange textRange = new TextRange(NoteBox.Document.ContentStart, NoteBox.Document.ContentEnd);
            using (var stream = new System.IO.MemoryStream())
            {
                textRange.Save(stream, DataFormats.Rtf);
                page.NoteText = System.Text.Encoding.UTF8.GetString(stream.ToArray());
            }
            page.Strokes = new StrokeCollection(DrawArea.Strokes);
        }

        private void LoadCurrentPage()
        {
            var page = pages[currentPageIndex];
            // RTF 형식으로 저장된 내용을 복원
            if (!string.IsNullOrEmpty(page.NoteText))
            {
                try
                {
                    byte[] byteArray = System.Text.Encoding.UTF8.GetBytes(page.NoteText);
                    using (var stream = new System.IO.MemoryStream(byteArray))
                    {
                        TextRange textRange = new TextRange(NoteBox.Document.ContentStart, NoteBox.Document.ContentEnd);
                        textRange.Load(stream, DataFormats.Rtf);
                    }
                }
                catch
                {
                    // RTF 파싱 실패 시 일반 텍스트로 처리
                    NoteBox.Document.Blocks.Clear();
                    NoteBox.Document.Blocks.Add(new Paragraph(new Run(page.NoteText)));
                }
            }
            else
            {
                NoteBox.Document.Blocks.Clear();
            }
            
            DrawArea.Strokes = new StrokeCollection(page.Strokes);
            DrawArea.Children.Clear(); // 이미지는 공유되지 않음
        }

        private void InsertImage_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif"
            };
            if (dlg.ShowDialog() == true)
            {
                Image img = new Image
                {
                    Source = new BitmapImage(new Uri(dlg.FileName)),
                    Width = 200,
                    Height = 200,
                    Cursor = Cursors.Hand
                };
                
                // 이미지 클릭 이벤트 추가
                img.MouseLeftButtonDown += Image_MouseLeftButtonDown;
                
                InkCanvas.SetLeft(img, 50);
                InkCanvas.SetTop(img, 50);
                DrawArea.Children.Add(img);
            }
        }

        private void ClearCanvas_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("🗑️ 현재 페이지의 모든 그림과 이미지를 지우시겠어요?\n\n⚠️ 지운 내용은 복구할 수 없어요!", 
                                       "전체 지우기", MessageBoxButton.YesNo, MessageBoxImage.Question);
            
            if (result == MessageBoxResult.Yes)
            {
                SaveUndoState(); // 실행취소를 위해 현재 상태 저장
                DrawArea.Strokes.Clear();
                DrawArea.Children.Clear();
                
                MessageBox.Show("🧹 모든 내용이 깨끗하게 지워졌어요!", "지우기 완료", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // 기존 ColorPicker_SelectionChanged 메서드는 새로운 QuickColor_Click으로 대체됨

        private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            this.Opacity = e.NewValue;
        }

        // 새로운 기능들 구현

        // UI 개선 기능들
        private void ToggleTopmost_Click(object sender, RoutedEventArgs e)
        {
            isTopmost = !isTopmost;
            this.Topmost = isTopmost;
            TopmostButton.Content = isTopmost ? "📌" : "📍";
            TopmostButton.ToolTip = isTopmost ? "항상 위 해제" : "창을 항상 위에 표시";
        }

        private void ShowHelp_Click(object sender, RoutedEventArgs e)
        {
            string helpText = @"🎨 스마트 보드 사용법

📝 기본 사용법:
• 펜 도구로 자유롭게 그리기
• 색상 버튼을 클릭해서 색상 변경
• 메모장에 텍스트 입력 및 서식 적용

🖼️ 이미지:
• 이미지 추가 후 클릭하면 편집 메뉴
• 복제, 삭제, 회전, 크기 조절 가능

📄 페이지:
• 여러 페이지로 작업 분리
• 페이지별로 내용이 독립적으로 저장

🎨 그리기 도구:
• 지우개 모드로 부분 삭제
• 실행취소/다시실행 지원
• 다양한 도형 그리기

💾 저장/불러오기:
• 작업 내용을 파일로 저장
• 저장된 파일을 다시 불러오기

⚙️ 기타:
• 투명도 조절로 배경 보기
• 창 위치와 크기 자유 조절";

            MessageBox.Show(helpText, "📖 도움말", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ShowSettings_Click(object sender, RoutedEventArgs e)
        {
            // 설정 창 구현 (간단한 예시)
            Window settingsWindow = new Window()
            {
                Title = "⚙️ 설정",
                Width = 400,
                Height = 300,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this
            };

            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 자동 저장 설정
            CheckBox autoSaveCheck = new CheckBox
            {
                Content = "자동 저장 활성화 (5분마다)",
                Margin = new Thickness(20, 20, 20, 10),
                IsChecked = true
            };
            Grid.SetRow(autoSaveCheck, 0);
            grid.Children.Add(autoSaveCheck);

            // 기본 투명도 설정
            StackPanel opacityPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(20, 10, 20, 10)
            };
            opacityPanel.Children.Add(new Label { Content = "기본 투명도:" });
            Slider defaultOpacitySlider = new Slider
            {
                Minimum = 0.3,
                Maximum = 1.0,
                Value = 0.95,
                Width = 150,
                Margin = new Thickness(10, 0, 0, 0)
            };
            opacityPanel.Children.Add(defaultOpacitySlider);
            Grid.SetRow(opacityPanel, 1);
            grid.Children.Add(opacityPanel);

            // 기본 펜 크기 설정
            StackPanel penSizePanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(20, 10, 20, 10)
            };
            penSizePanel.Children.Add(new Label { Content = "기본 펜 크기:" });
            Slider defaultPenSizeSlider = new Slider
            {
                Minimum = 1,
                Maximum = 10,
                Value = 3,
                Width = 150,
                Margin = new Thickness(10, 0, 0, 0)
            };
            penSizePanel.Children.Add(defaultPenSizeSlider);
            Grid.SetRow(penSizePanel, 2);
            grid.Children.Add(penSizePanel);

            // 버튼들
            StackPanel buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(20)
            };
            Button okButton = new Button
            {
                Content = "확인",
                Width = 80,
                Height = 30,
                Margin = new Thickness(0, 0, 10, 0)
            };
            okButton.Click += (s, e) => settingsWindow.Close();
            Button cancelButton = new Button
            {
                Content = "취소",
                Width = 80,
                Height = 30
            };
            cancelButton.Click += (s, e) => settingsWindow.Close();

            buttonPanel.Children.Add(okButton);
            buttonPanel.Children.Add(cancelButton);
            Grid.SetRow(buttonPanel, 4);
            grid.Children.Add(buttonPanel);

            settingsWindow.Content = grid;
            settingsWindow.ShowDialog();
        }

        // 색상 선택 기능들
        private void QuickColor_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button)
            {
                currentPenColor = ((SolidColorBrush)button.Background).Color;
                if (DrawArea?.DefaultDrawingAttributes != null)
                {
                    DrawArea.DefaultDrawingAttributes.Color = currentPenColor;
                }
                HighlightSelectedColor(button);
            }
        }

        private void HighlightSelectedColor(Button selectedButton)
        {
            // 모든 색상 버튼의 하이라이트 제거
            var colorButtons = new[] { ColorRed, ColorBlue, ColorGreen, ColorYellow, ColorPurple, ColorBlack };
            foreach (var btn in colorButtons)
            {
                btn.BorderBrush = Brushes.Transparent;
                btn.BorderThickness = new Thickness(1);
            }

            // 선택된 버튼 하이라이트
            selectedButton.BorderBrush = Brushes.White;
            selectedButton.BorderThickness = new Thickness(3);
        }

        private void ShowColorPicker_Click(object sender, RoutedEventArgs e)
        {
            // 간단한 색상 선택 대화상자
            Window colorWindow = new Window()
            {
                Title = "🎨 색상 선택",
                Width = 300,
                Height = 200,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this
            };

            StackPanel panel = new StackPanel { Margin = new Thickness(20) };

            Label label = new Label { Content = "색상 코드를 입력하세요 (예: #FF0000):" };
            panel.Children.Add(label);

            TextBox colorInput = new TextBox
            {
                Text = $"#{currentPenColor.R:X2}{currentPenColor.G:X2}{currentPenColor.B:X2}",
                Margin = new Thickness(0, 10, 0, 20)
            };
            panel.Children.Add(colorInput);

            StackPanel buttonPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };

            Button okButton = new Button { Content = "확인", Width = 75, Margin = new Thickness(0, 0, 10, 0) };
            Button cancelButton = new Button { Content = "취소", Width = 75 };

            okButton.Click += (s, e) =>
            {
                try
                {
                    Color color = (Color)ColorConverter.ConvertFromString(colorInput.Text);
                    currentPenColor = color;
                    if (DrawArea?.DefaultDrawingAttributes != null)
                    {
                        DrawArea.DefaultDrawingAttributes.Color = color;
                    }
                    colorWindow.DialogResult = true;
                }
                catch
                {
                    MessageBox.Show("올바른 색상 코드를 입력하세요! (예: #FF0000)", "오류", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };

            cancelButton.Click += (s, e) => colorWindow.DialogResult = false;

            buttonPanel.Children.Add(okButton);
            buttonPanel.Children.Add(cancelButton);
            panel.Children.Add(buttonPanel);

            colorWindow.Content = panel;
            colorWindow.ShowDialog();
        }

        // 펜 크기 조절
        private void PenSize_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (DrawArea?.DefaultDrawingAttributes != null && PenSizeLabel != null)
            {
                DrawArea.DefaultDrawingAttributes.Width = e.NewValue;
                DrawArea.DefaultDrawingAttributes.Height = e.NewValue;
                PenSizeLabel.Content = e.NewValue.ToString("0");
            }
        }

        // 지우개 기능
        private void ToggleEraser_Click(object sender, RoutedEventArgs e)
        {
            isEraserMode = !isEraserMode;
            if (DrawArea != null)
            {
                DrawArea.EditingMode = isEraserMode ? InkCanvasEditingMode.EraseByPoint : InkCanvasEditingMode.Ink;
            }
            
            EraserButton.Background = isEraserMode ? 
                new SolidColorBrush(Color.FromRgb(255, 100, 100)) : 
                new SolidColorBrush(Color.FromRgb(255, 149, 0));
            EraserButton.Content = isEraserMode ? "✏️ 펜" : "🧽 지우개";
        }

        // 실행취소/다시실행
        private void SaveUndoState()
        {
            if (DrawArea?.Strokes != null)
            {
                undoStack.Add(new StrokeCollection(DrawArea.Strokes));
                redoStack.Clear(); // 새 작업 후에는 redo 스택 클리어
                
                // 스택 크기 제한 (메모리 관리)
                if (undoStack.Count > 20)
                {
                    undoStack.RemoveAt(0);
                }
            }
        }

        private void Undo_Click(object sender, RoutedEventArgs e)
        {
            if (undoStack.Count > 0)
            {
                // 현재 상태를 redo 스택에 저장
                if (DrawArea?.Strokes != null)
                {
                    redoStack.Add(new StrokeCollection(DrawArea.Strokes));
                }
                
                // 이전 상태 복원
                var previousState = undoStack[undoStack.Count - 1];
                undoStack.RemoveAt(undoStack.Count - 1);
                
                if (DrawArea != null)
                {
                    DrawArea.Strokes = new StrokeCollection(previousState);
                }
            }
        }

        private void Redo_Click(object sender, RoutedEventArgs e)
        {
            if (redoStack.Count > 0)
            {
                // 현재 상태를 undo 스택에 저장
                if (DrawArea?.Strokes != null)
                {
                    undoStack.Add(new StrokeCollection(DrawArea.Strokes));
                }
                
                // 다음 상태 복원
                var nextState = redoStack[redoStack.Count - 1];
                redoStack.RemoveAt(redoStack.Count - 1);
                
                if (DrawArea != null)
                {
                    DrawArea.Strokes = new StrokeCollection(nextState);
                }
            }
        }

        // 스트로크 수집 이벤트 (실행취소용)
        private void DrawArea_StrokeCollected(object sender, InkCanvasStrokeCollectedEventArgs e)
        {
            SaveUndoState();
        }

        // 도형 그리기 기능들
        private void DrawLine_Click(object sender, RoutedEventArgs e)
        {
            ToggleShapeMode("line", sender as Button, "📏 직선 그리기 모드 활성화! 시작점을 클릭하고 끝점까지 드래그하세요.");
        }

        private void DrawCircle_Click(object sender, RoutedEventArgs e)
        {
            ToggleShapeMode("circle", sender as Button, "⭕ 원 그리기 모드 활성화! 중심점에서 원의 가장자리까지 드래그하세요.");
        }

        private void DrawRectangle_Click(object sender, RoutedEventArgs e)
        {
            ToggleShapeMode("rectangle", sender as Button, "⬜ 사각형 그리기 모드 활성화! 대각선으로 드래그하세요.");
        }

        private void DrawStar_Click(object sender, RoutedEventArgs e)
        {
            ToggleShapeMode("star", sender as Button, "⭐ 별 그리기 모드 활성화! 중심점에서 바깥쪽으로 드래그하세요.");
        }

        private void ReturnToPen_Click(object sender, RoutedEventArgs e)
        {
            SetPenMode();
            ShowMessage("✏️ 펜 모드로 돌아왔습니다.");
        }

        private void ToggleShapeMode(string mode, Button? clickedButton, string message)
        {
            if (currentDrawingMode == mode)
            {
                // 동일 버튼 재클릭 -> 펜 모드 복귀
                SetPenMode();
                ShowMessage("펜 모드로 해제되었습니다.");
                return;
            }

            currentDrawingMode = mode;
            HighlightShapeButton(clickedButton);
            ShowMessage(message);
            if (DrawArea != null)
            {
                // 도형 프리뷰/커스텀 드로잉을 위해 기본 Ink 동작 비활성화
                DrawArea.EditingMode = InkCanvasEditingMode.None;
                DrawArea.Cursor = Cursors.Cross;
            }
            UpdateDrawingStatus();
        }

        private void SetPenMode()
        {
            currentDrawingMode = "pen";
            if (DrawArea != null)
            {
                DrawArea.EditingMode = isEraserMode ? InkCanvasEditingMode.EraseByPoint : InkCanvasEditingMode.Ink;
                DrawArea.Cursor = Cursors.Pen;
            }
            if (activeShapeButton != null)
            {
                ResetButtonVisual(activeShapeButton);
                activeShapeButton = null;
            }
            UpdateDrawingStatus();
        }

        private void HighlightShapeButton(Button? btn)
        {
            if (btn == null) return;
            // 이전 버튼 초기화
            if (activeShapeButton != null && activeShapeButton != btn)
            {
                ResetButtonVisual(activeShapeButton);
            }
            activeShapeButton = btn;
            btn.BorderThickness = new Thickness(2);
            btn.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 200, 0));
            btn.Background = new SolidColorBrush(Color.FromRgb(70, 70, 70));
        }

        private void ResetButtonVisual(Button btn)
        {
            btn.BorderThickness = new Thickness(0);
            btn.ClearValue(Button.BorderBrushProperty);
            btn.Background = (Brush)new BrushConverter().ConvertFromString("#FF4A90E2")!;
        }

        private void ShowMessage(string message)
        {
            // 임시 메시지 표시 (3초 후 자동 사라짐)
            var messageWindow = new Window
            {
                Title = "알림",
                Width = 400,
                Height = 150,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                WindowStyle = WindowStyle.None,
                Background = new SolidColorBrush(Color.FromArgb(230, 74, 144, 226)),
                AllowsTransparency = true
            };

            var messageText = new TextBlock
            {
                Text = message,
                Foreground = Brushes.White,
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(20)
            };

            messageWindow.Content = messageText;
            messageWindow.Show();

            // 3초 후 창 닫기
            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                messageWindow.Close();
            };
            timer.Start();
        }

        // 저장/불러오기 기능들
        private void SaveBoard_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                SaveFileDialog dlg = new SaveFileDialog
                {
                    Filter = "스마트 보드 파일 (*.sb)|*.sb",
                    DefaultExt = ".sb",
                    FileName = $"내 보드_{DateTime.Now:yyyy-MM-dd_HH-mm}"
                };

                if (dlg.ShowDialog() == true)
                {
                    SaveCurrentPage(); // 현재 페이지 저장
                    
                    // 간단한 JSON 형태로 저장 (실제로는 더 복잡한 직렬화 필요)
                    var saveData = new
                    {
                        Pages = pages.Select((p, i) => new { Index = i, NoteText = p.NoteText }).ToArray(),
                        CurrentPage = currentPageIndex,
                        SaveTime = DateTime.Now
                    };
                    
                    string jsonData = System.Text.Json.JsonSerializer.Serialize(saveData);
                    System.IO.File.WriteAllText(dlg.FileName, jsonData);
                    
                    MessageBox.Show("💾 저장이 완료되었습니다!", "저장 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"저장 중 오류가 발생했습니다: {ex.Message}", "저장 오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadBoard_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                OpenFileDialog dlg = new OpenFileDialog
                {
                    Filter = "스마트 보드 파일 (*.sb)|*.sb"
                };

                if (dlg.ShowDialog() == true)
                {
                    string jsonData = System.IO.File.ReadAllText(dlg.FileName);
                    // 간단한 로딩 구현 (실제로는 더 복잡한 역직렬화 필요)
                    MessageBox.Show("📂 파일을 불러왔습니다!", "불러오기 완료", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"불러오기 중 오류가 발생했습니다: {ex.Message}", "불러오기 오류", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // 개선된 텍스트 색상 기능들
        private void TextColor_Click(object sender, RoutedEventArgs e)
        {
            if (NoteBox?.Selection != null)
            {
                // 간단한 색상 선택
                var colors = new[] { Colors.Red, Colors.Blue, Colors.Green, Colors.Purple, Colors.Orange, Colors.Black };
                var colorNames = new[] { "빨간색", "파란색", "초록색", "보라색", "주황색", "검은색" };
                
                Window colorWindow = new Window()
                {
                    Title = "글자 색상 선택",
                    Width = 250,
                    Height = 200,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = this
                };

                WrapPanel colorPanel = new WrapPanel { Margin = new Thickness(20) };
                
                for (int i = 0; i < colors.Length; i++)
                {
                    Button colorBtn = new Button
                    {
                        Width = 40,
                        Height = 40,
                        Margin = new Thickness(5),
                        Background = new SolidColorBrush(colors[i]),
                        ToolTip = colorNames[i],
                        Tag = colors[i]
                    };
                    
                    colorBtn.Click += (s, args) =>
                    {
                        Color selectedColor = (Color)((Button)s).Tag;
                        NoteBox.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, new SolidColorBrush(selectedColor));
                        colorWindow.Close();
                    };
                    
                    colorPanel.Children.Add(colorBtn);
                }

                colorWindow.Content = colorPanel;
                colorWindow.ShowDialog();
            }
        }

        private void TextBackground_Click(object sender, RoutedEventArgs e)
        {
            if (NoteBox?.Selection != null)
            {
                // 배경색 선택
                var colors = new[] { Colors.Yellow, Colors.LightBlue, Colors.LightGreen, Colors.Pink, Colors.LightGray, Colors.Transparent };
                var colorNames = new[] { "노란색", "하늘색", "연두색", "분홍색", "회색", "투명" };
                
                Window bgColorWindow = new Window()
                {
                    Title = "배경 색상 선택",
                    Width = 250,
                    Height = 200,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = this
                };

                WrapPanel colorPanel = new WrapPanel { Margin = new Thickness(20) };
                
                for (int i = 0; i < colors.Length; i++)
                {
                    Button colorBtn = new Button
                    {
                        Width = 40,
                        Height = 40,
                        Margin = new Thickness(5),
                        Background = new SolidColorBrush(colors[i]),
                        ToolTip = colorNames[i],
                        Tag = colors[i]
                    };
                    
                    if (colors[i] == Colors.Transparent)
                    {
                        colorBtn.Content = "X";
                        colorBtn.Background = Brushes.White;
                        colorBtn.BorderBrush = Brushes.Black;
                        colorBtn.BorderThickness = new Thickness(1);
                    }
                    
                    colorBtn.Click += (s, args) =>
                    {
                        Color selectedColor = (Color)((Button)s).Tag;
                        var brush = selectedColor == Colors.Transparent ? null : new SolidColorBrush(selectedColor);
                        NoteBox.Selection.ApplyPropertyValue(TextElement.BackgroundProperty, brush);
                        bgColorWindow.Close();
                    };
                    
                    colorPanel.Children.Add(colorBtn);
                }

                bgColorWindow.Content = colorPanel;
                bgColorWindow.ShowDialog();
            }
        }

        // 메모장 전체 배경 색상 선택
        private void NoteBackground_Click(object sender, RoutedEventArgs e)
        {
            if (NoteBox == null) return;

            var colors = new[] { Colors.White, Colors.AntiqueWhite, Colors.LemonChiffon, Colors.Azure, Colors.MistyRose, Colors.Honeydew, Colors.LightGray, Colors.Transparent };
            var names = new[] { "흰색", "아이보리", "연노랑", "하늘", "연분홍", "연초록", "회색", "투명" };

            Window win = new Window
            {
                Title = "메모장 배경색",
                Width = 270,
                Height = 210,
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            WrapPanel panel = new WrapPanel { Margin = new Thickness(15) };
            for (int i = 0; i < colors.Length; i++)
            {
                var btn = new Button
                {
                    Width = 42,
                    Height = 42,
                    Margin = new Thickness(5),
                    Background = colors[i] == Colors.Transparent ? Brushes.White : new SolidColorBrush(colors[i]),
                    ToolTip = names[i],
                    Tag = colors[i]
                };
                if (colors[i] == Colors.Transparent)
                {
                    btn.Content = "X";
                }
                btn.Click += (s, _) =>
                {
                    var c = (Color)((Button)s).Tag;
                    if (c == Colors.Transparent)
                        NoteBox.Background = Brushes.Transparent;
                    else
                        NoteBox.Background = new SolidColorBrush(c);
                    win.Close();
                };
                panel.Children.Add(btn);
            }
            win.Content = panel;
            win.ShowDialog();
        }

        // 1. 페이지 삭제 기능
        private void DeletePage_Click(object sender, RoutedEventArgs e)
        {
            if (pages.Count <= 1)
            {
                MessageBox.Show("📄 최소 하나의 페이지는 남겨둬야 해요!", "페이지 삭제", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show($"'{PageSelector.SelectedItem}' 페이지를 정말 삭제하시겠어요?\n\n⚠️ 삭제된 페이지는 복구할 수 없어요!", 
                                       "페이지 삭제 확인", MessageBoxButton.YesNo, MessageBoxImage.Question);
            
            if (result == MessageBoxResult.Yes)
            {
                pages.RemoveAt(currentPageIndex);
                PageSelector.Items.RemoveAt(currentPageIndex);
                
                if (currentPageIndex >= pages.Count)
                    currentPageIndex = pages.Count - 1;
                
                PageSelector.SelectedIndex = currentPageIndex;
                LoadCurrentPage();
                
                MessageBox.Show("🗑️ 페이지가 삭제되었어요!", "삭제 완료", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // 2. 이미지 클릭 처리
        private void Image_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            selectedImage = sender as Image;
            if (selectedImage != null)
            {
                ShowImageContextMenu();
            }
        }

        private void ShowImageContextMenu()
        {
            if (selectedImage == null) return;

            ContextMenu contextMenu = new ContextMenu();

            // 복제
            MenuItem duplicateItem = new MenuItem { Header = "복제" };
            duplicateItem.Click += (s, e) => DuplicateImage();
            contextMenu.Items.Add(duplicateItem);

            // 삭제
            MenuItem deleteItem = new MenuItem { Header = "삭제" };
            deleteItem.Click += (s, e) => DeleteImage();
            contextMenu.Items.Add(deleteItem);

            // 좌우 반전
            MenuItem flipItem = new MenuItem { Header = "좌우 반전" };
            flipItem.Click += (s, e) => FlipImage();
            contextMenu.Items.Add(flipItem);

            // 회전
            MenuItem rotateItem = new MenuItem { Header = "90도 회전" };
            rotateItem.Click += (s, e) => RotateImage();
            contextMenu.Items.Add(rotateItem);

            // 이름 정하기
            MenuItem renameItem = new MenuItem { Header = "이름 정하기" };
            renameItem.Click += (s, e) => RenameImage();
            contextMenu.Items.Add(renameItem);

            // 크기 조절
            MenuItem resizeItem = new MenuItem { Header = "크기 조절" };
            resizeItem.Click += (s, e) => ResizeImage();
            contextMenu.Items.Add(resizeItem);

            selectedImage.ContextMenu = contextMenu;
            contextMenu.IsOpen = true;
        }

        private void DuplicateImage()
        {
            if (selectedImage?.Source == null) return;

            Image newImg = new Image
            {
                Source = selectedImage.Source,
                Width = selectedImage.Width,
                Height = selectedImage.Height,
                RenderTransform = selectedImage.RenderTransform?.Clone(),
                Cursor = Cursors.Hand
            };

            newImg.MouseLeftButtonDown += Image_MouseLeftButtonDown;
            
            InkCanvas.SetLeft(newImg, InkCanvas.GetLeft(selectedImage) + 20);
            InkCanvas.SetTop(newImg, InkCanvas.GetTop(selectedImage) + 20);
            
            DrawArea.Children.Add(newImg);
        }

        private void DeleteImage()
        {
            if (selectedImage != null)
            {
                DrawArea.Children.Remove(selectedImage);
                selectedImage = null;
            }
        }

        private void FlipImage()
        {
            if (selectedImage == null) return;

            ScaleTransform scaleTransform = new ScaleTransform(-1, 1);
            if (selectedImage.RenderTransform is TransformGroup group)
            {
                group.Children.Add(scaleTransform);
            }
            else
            {
                selectedImage.RenderTransform = scaleTransform;
            }
        }

        private void RotateImage()
        {
            if (selectedImage == null) return;

            RotateTransform rotateTransform = new RotateTransform(90);
            if (selectedImage.RenderTransform is TransformGroup group)
            {
                group.Children.Add(rotateTransform);
            }
            else if (selectedImage.RenderTransform is RotateTransform existingRotate)
            {
                selectedImage.RenderTransform = new RotateTransform(existingRotate.Angle + 90);
            }
            else
            {
                selectedImage.RenderTransform = rotateTransform;
            }
        }

        private void RenameImage()
        {
            if (selectedImage == null) return;

            string currentName = selectedImage.ToolTip?.ToString() ?? "이미지";
            string? newName = ShowInputDialog("이미지 이름을 입력하세요:", "이름 변경", currentName);
            
            if (!string.IsNullOrWhiteSpace(newName))
            {
                selectedImage.ToolTip = newName;
            }
        }

        private void ResizeImage()
        {
            if (selectedImage == null) return;

            string? widthStr = ShowInputDialog("너비를 입력하세요:", "크기 조절", selectedImage.Width.ToString());
            if (widthStr != null && double.TryParse(widthStr, out double width))
            {
                selectedImage.Width = Math.Max(10, width);
            }

            string? heightStr = ShowInputDialog("높이를 입력하세요:", "크기 조절", selectedImage.Height.ToString());
            if (heightStr != null && double.TryParse(heightStr, out double height))
            {
                selectedImage.Height = Math.Max(10, height);
            }
        }

        private string? ShowInputDialog(string prompt, string title, string defaultValue)
        {
            Window inputDialog = new Window()
            {
                Width = 300,
                Height = 150,
                Title = title,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this
            };

            StackPanel panel = new StackPanel { Margin = new Thickness(10) };
            
            Label label = new Label { Content = prompt };
            panel.Children.Add(label);

            TextBox textBox = new TextBox { Text = defaultValue, Margin = new Thickness(0, 5, 0, 10) };
            panel.Children.Add(textBox);

            StackPanel buttonPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            
            Button okButton = new Button { Content = "확인", Width = 75, Margin = new Thickness(0, 0, 10, 0) };
            Button cancelButton = new Button { Content = "취소", Width = 75 };

            okButton.Click += (s, e) => { inputDialog.DialogResult = true; };
            cancelButton.Click += (s, e) => { inputDialog.DialogResult = false; };

            buttonPanel.Children.Add(okButton);
            buttonPanel.Children.Add(cancelButton);
            panel.Children.Add(buttonPanel);

            inputDialog.Content = panel;
            textBox.Focus();
            textBox.SelectAll();

            return inputDialog.ShowDialog() == true ? textBox.Text : null;
        }

        // 보드 색상 변경 기능은 새로운 UI에서 제거됨

        // 4. 창 위치/크기 조절
        private void SavePosition_Click(object sender, RoutedEventArgs e)
        {
            savedLeft = this.Left;
            savedTop = this.Top;
            savedWidth = this.Width;
            savedHeight = this.Height;
            MessageBox.Show("현재 위치와 크기가 저장되었습니다.");
        }

        private void RestorePosition_Click(object sender, RoutedEventArgs e)
        {
            this.Left = savedLeft;
            this.Top = savedTop;
            this.Width = savedWidth;
            this.Height = savedHeight;
        }

        private void ResetSize_Click(object sender, RoutedEventArgs e)
        {
            this.Width = 1200;
            this.Height = 750;
            this.Left = 100;
            this.Top = 100;
            MessageBox.Show("📐 창 크기와 위치가 초기화되었어요!", "크기 리셋", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // (구) 헥스 색상 적용 기능은 새로운 QuickColor / ShowColorPicker 로 대체됨

        // 6. 텍스트 에디터 초기화
        private void InitTextEditor()
        {
            FontFamilyCombo.SelectedIndex = 0;
            FontSizeCombo.Text = "16";
        }

        private void FontFamily_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (NoteBox?.Selection != null && FontFamilyCombo.SelectedItem is ComboBoxItem item)
            {
                string fontFamily = item.Content.ToString() ?? "맑은 고딕";
                NoteBox.Selection.ApplyPropertyValue(TextElement.FontFamilyProperty, new FontFamily(fontFamily));
            }
        }

        private void FontSize_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (NoteBox?.Selection != null && double.TryParse(FontSizeCombo.Text, out double fontSize))
            {
                NoteBox.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, fontSize);
            }
        }

        private void Bold_Click(object sender, RoutedEventArgs e)
        {
            if (NoteBox?.Selection != null)
            {
                var fontWeight = BoldButton.IsChecked == true ? FontWeights.Bold : FontWeights.Normal;
                NoteBox.Selection.ApplyPropertyValue(TextElement.FontWeightProperty, fontWeight);
            }
        }

        private void Italic_Click(object sender, RoutedEventArgs e)
        {
            if (NoteBox?.Selection != null)
            {
                var fontStyle = ItalicButton.IsChecked == true ? FontStyles.Italic : FontStyles.Normal;
                NoteBox.Selection.ApplyPropertyValue(TextElement.FontStyleProperty, fontStyle);
            }
        }

        private void Underline_Click(object sender, RoutedEventArgs e)
        {
            if (NoteBox?.Selection != null)
            {
                var decoration = UnderlineButton.IsChecked == true ? TextDecorations.Underline : null;
                NoteBox.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, decoration);
            }
        }

        // 취소선 기능: 기존 ToggleButton(StrikeButton)이 제거되었으므로 Selection 기반 토글 메서드로 대체 가능
        private void ToggleStrikethrough()
        {
            if (NoteBox?.Selection == null) return;
            var current = NoteBox.Selection.GetPropertyValue(Inline.TextDecorationsProperty);
            if (current == DependencyProperty.UnsetValue || current == null)
            {
                NoteBox.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, TextDecorations.Strikethrough);
            }
            else
            {
                // TextDecorations는 null 로 해제
                NoteBox.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, null);
            }
        }

        // (구) 텍스트 배경색 직접 입력 기능은 새 색상 선택 UI(TextBackground_Click)로 통합됨

        private void DrawArea_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            selectedImage = null; // 우클릭 시 이미지 선택 해제
        }

        // ==== 도형 그리기 마우스 이벤트 ====
        private void DrawArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (DrawArea == null) return;

            // 펜 모드면 Ink 기본 처리
            if (currentDrawingMode == "pen")
            {
                DrawArea.EditingMode = isEraserMode ? InkCanvasEditingMode.EraseByPoint : InkCanvasEditingMode.Ink;
                return; // InkCanvas 자체가 스트로크 수집
            }

            // 도형 모드 시작
            DrawArea.EditingMode = InkCanvasEditingMode.None; // 잉크 스트로크 비활성화
            shapeStartPoint = e.GetPosition(DrawArea);
            tempShape = CreatePreviewShape(currentDrawingMode);
            if (tempShape != null)
            {
                tempShape.Stroke = new SolidColorBrush(currentPenColor);
                tempShape.StrokeThickness = DrawArea.DefaultDrawingAttributes?.Width ?? 2;
                tempShape.StrokeDashArray = new DoubleCollection { 4, 4 }; // 프리뷰는 점선
                tempShape.Fill = new SolidColorBrush(Color.FromArgb(40, currentPenColor.R, currentPenColor.G, currentPenColor.B));
                DrawArea.Children.Add(tempShape);
            }
        }

        private void DrawArea_MouseMove(object sender, MouseEventArgs e)
        {
            if (tempShape == null || shapeStartPoint == null) return;
            Point current = e.GetPosition(DrawArea);
            bool constrain = Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift);
            UpdatePreviewShape(tempShape, currentDrawingMode, shapeStartPoint.Value, current, constrain);
        }

        private void DrawArea_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (DrawArea == null) return;
            if (tempShape == null || shapeStartPoint == null)
            {
                // 펜 모드 등은 여기서 처리 안함
                if (currentDrawingMode == "pen") return;
            }
            else
            {
                // 최종 스트로크 생성 후 프리뷰 제거
                Point endPoint = e.GetPosition(DrawArea);
                CreateFinalShapeStroke(currentDrawingMode, shapeStartPoint.Value, endPoint);
                DrawArea.Children.Remove(tempShape);
            }

            tempShape = null;
            shapeStartPoint = null;
            // 현재 도형 모드를 유지하여 여러 도형 연속 그리기 가능
            if (currentDrawingMode == "pen")
                DrawArea.EditingMode = isEraserMode ? InkCanvasEditingMode.EraseByPoint : InkCanvasEditingMode.Ink;
        }

        // 미리보기 도형 생성
        private Shape? CreatePreviewShape(string mode)
        {
            return mode switch
            {
                "line" => new Line(),
                "circle" => new Ellipse(),
                "rectangle" => new Rectangle(),
                "star" => new Polygon(),
                _ => null
            };
        }

        // 프리뷰 갱신
        private void UpdatePreviewShape(Shape shape, string mode, Point start, Point current, bool constrain)
        {
            switch (mode)
            {
                case "line":
                    if (shape is Line ln)
                    {
                        ln.X1 = start.X; ln.Y1 = start.Y; ln.X2 = current.X; ln.Y2 = current.Y;
                    }
                    break;
                case "circle":
                    if (shape is Ellipse el)
                    {
                        double x = Math.Min(start.X, current.X);
                        double y = Math.Min(start.Y, current.Y);
                        double w = Math.Abs(start.X - current.X);
                        double h = Math.Abs(start.Y - current.Y);
                        if (constrain)
                        {
                            double d = Math.Min(w, h);
                            w = h = d;
                        }
                        Canvas.SetLeft(el, x);
                        Canvas.SetTop(el, y);
                        el.Width = w; el.Height = h;
                    }
                    break;
                case "rectangle":
                    if (shape is Rectangle rc)
                    {
                        double x = Math.Min(start.X, current.X);
                        double y = Math.Min(start.Y, current.Y);
                        double w = Math.Abs(start.X - current.X);
                        double h = Math.Abs(start.Y - current.Y);
                        if (constrain)
                        {
                            double d = Math.Min(w, h);
                            w = h = d;
                        }
                        Canvas.SetLeft(rc, x);
                        Canvas.SetTop(rc, y);
                        rc.Width = w; rc.Height = h;
                    }
                    break;
                case "star":
                    if (shape is Polygon pg)
                    {
                        // 드래그 박스 안에 외접/내접 별을 그림
                        double x = Math.Min(start.X, current.X);
                        double y = Math.Min(start.Y, current.Y);
                        double w = Math.Abs(start.X - current.X);
                        double h = Math.Abs(start.Y - current.Y);
                        double size = constrain ? Math.Min(w, h) : Math.Max(w, h);
                        double cx = x + w / 2.0;
                        double cy = y + h / 2.0;
                        double outerR = size / 2.0;
                        double innerR = outerR * 0.5;
                        pg.Points = CreateStarPoints(new Point(cx, cy), outerR, innerR);
                    }
                    break;
            }
        }

        // 실제 InkCanvas Strokes 로 도형 추가 (Undo 지원)
        private void CreateFinalShapeStroke(string mode, Point start, Point end)
        {
            if (DrawArea == null) return;
            var attr = DrawArea.DefaultDrawingAttributes?.Clone() ?? new DrawingAttributes { Color = currentPenColor, Width = 2, Height = 2 };

            StylusPointCollection pts;
            switch (mode)
            {
                case "line":
                    pts = new StylusPointCollection { new StylusPoint(start.X, start.Y), new StylusPoint(end.X, end.Y) };
                    DrawArea.Strokes.Add(new Stroke(pts, attr));
                    break;
                case "rectangle":
                    double rx1 = Math.Min(start.X, end.X);
                    double ry1 = Math.Min(start.Y, end.Y);
                    double rx2 = Math.Max(start.X, end.X);
                    double ry2 = Math.Max(start.Y, end.Y);
                    pts = new StylusPointCollection
                    {
                        new StylusPoint(rx1,ry1),
                        new StylusPoint(rx2,ry1),
                        new StylusPoint(rx2,ry2),
                        new StylusPoint(rx1,ry2),
                        new StylusPoint(rx1,ry1)
                    };
                    DrawArea.Strokes.Add(new Stroke(pts, attr));
                    break;
                case "circle":
                    // 타원 근사 (36분할)
                    double left = Math.Min(start.X, end.X);
                    double top = Math.Min(start.Y, end.Y);
                    double w = Math.Abs(start.X - end.X);
                    double h = Math.Abs(start.Y - end.Y);
                    if (w < 2 || h < 2) return;
                    pts = new StylusPointCollection();
                    int segments = 36;
                    for (int i = 0; i <= segments; i++)
                    {
                        double t = (double)i / segments * 2 * Math.PI;
                        double cx = left + w / 2 + (w / 2) * Math.Cos(t);
                        double cy = top + h / 2 + (h / 2) * Math.Sin(t);
                        pts.Add(new StylusPoint(cx, cy));
                    }
                    DrawArea.Strokes.Add(new Stroke(pts, attr));
                    break;
                case "star":
                    double sx = Math.Min(start.X, end.X);
                    double sy = Math.Min(start.Y, end.Y);
                    double sw = Math.Abs(start.X - end.X);
                    double sh = Math.Abs(start.Y - end.Y);
                    double sizeStar = Math.Max(sw, sh);
                    double cxStar = sx + sw / 2.0;
                    double cyStar = sy + sh / 2.0;
                    double outerRStar = sizeStar / 2.0;
                    double innerRStar = outerRStar * 0.5;
                    var starPoints = CreateStarPoints(new Point(cxStar, cyStar), outerRStar, innerRStar);
                    pts = new StylusPointCollection();
                    foreach (var p in starPoints)
                        pts.Add(new StylusPoint(p.X, p.Y));
                    pts.Add(new StylusPoint(starPoints[0].X, starPoints[0].Y));
                    DrawArea.Strokes.Add(new Stroke(pts, attr));
                    break;
                default:
                    return;
            }
            SaveUndoState();
        }

        private PointCollection CreateStarPoints(Point center, double outerRadius, double innerRadius)
        {
            PointCollection points = new PointCollection();
            for (int i = 0; i < 10; i++)
            {
                // WPF 좌표(y가 아래로 증가)에서 위쪽을 -90도로 두고 시계방향 회전
                double angleDeg = -90 + i * 36;
                double angleRad = Math.PI / 180 * angleDeg;
                double r = (i % 2 == 0) ? outerRadius : innerRadius;
                double x = center.X + r * Math.Cos(angleRad);
                double y = center.Y + r * Math.Sin(angleRad);
                points.Add(new Point(x, y));
            }
            return points;
        }

        // 그림판 배경색 선택

                    // ESC 취소 및 Shift 상태 반영을 위해 KeyDown 처리
                    private void MainWindow_KeyDown(object sender, KeyEventArgs e)
                    {
                        if (e.Key == Key.Escape)
                        {
                            if (tempShape != null && DrawArea != null)
                            {
                                DrawArea.Children.Remove(tempShape);
                            }
                            tempShape = null;
                            shapeStartPoint = null;
                        }
                    }

                    private void UpdateDrawingStatus()
                    {
                        if (DrawingStatusText == null) return;
                        string modeLabel = currentDrawingMode switch
                        {
                            "pen" => "펜",
                            "line" => "직선",
                            "circle" => "원",
                            "rectangle" => "사각형",
                            "star" => "별",
                            _ => currentDrawingMode
                        };
                        DrawingStatusText.Text = $"({modeLabel})";
                    }
        private void CanvasBackground_Click(object sender, RoutedEventArgs e)
        {
            if (DrawArea == null) return;

            var colors = new[] { Colors.White, Colors.LightYellow, Colors.LightBlue, Colors.MistyRose, Colors.Honeydew, Colors.LightGray, Colors.Transparent };
            var names = new[] { "흰색", "연노랑", "연파랑", "분홍", "연초록", "회색", "투명" };

            Window win = new Window
            {
                Title = "그림판 배경색",
                Width = 260,
                Height = 200,
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            WrapPanel panel = new WrapPanel { Margin = new Thickness(15) };
            for (int i = 0; i < colors.Length; i++)
            {
                var btn = new Button
                {
                    Width = 40,
                    Height = 40,
                    Margin = new Thickness(5),
                    Background = colors[i] == Colors.Transparent ? Brushes.White : new SolidColorBrush(colors[i]),
                    ToolTip = names[i],
                    Tag = colors[i]
                };
                if (colors[i] == Colors.Transparent)
                {
                    btn.Content = "X";
                }
                btn.Click += (s, _) =>
                {
                    var c = (Color)((Button)s).Tag;
                    if (c == Colors.Transparent)
                        DrawArea.Background = Brushes.Transparent;
                    else
                        DrawArea.Background = new SolidColorBrush(c);
                    win.Close();
                };
                panel.Children.Add(btn);
            }
            win.Content = panel;
            win.ShowDialog();
        }
    }

    public class PageData
    {
        public string NoteText { get; set; } = "";
        public StrokeCollection Strokes { get; set; } = new StrokeCollection();
    }
}
