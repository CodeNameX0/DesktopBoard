# 스마트 보드 (DesktopBoard)

Windows WPF 기반의 다기능 메모 & 스케치 보드 애플리케이션입니다. 펜/도형 그리기, 다중 페이지 메모, 이미지 삽입 및 편집, 서식 있는 텍스트, 배경/색상 팔레트 등을 지원합니다.

## 주요 기능
- 페이지 관리: 페이지 추가 / 삭제, 각 페이지별 메모 + 그림 분리 저장
- 메모 편집: 글꼴, 크기, Bold / Italic / Underline, 글자색, 선택 배경색, 메모장 전체 배경색
- 그림판: 펜 두께 조절, 빠른 색상 버튼, 사용자 정의 색상 선택, 지우개, 실행취소/다시실행
- 도형 그리기: 직선 / 원 / 사각형 / 별 (Shift 로 정비율, ESC 로 취소, 프리뷰 표시)
- 이미지: 삽입, 복제, 삭제, 회전, 좌우반전, 크기 조절, 이름 변경
- 창 관리: 위치/크기 저장 및 복원, 투명도 조절, 항상 위 토글
- 보드 저장/불러오기(기본 구조 – 확장 가능)

## 실행 방법
```powershell
dotnet build DesktopBoard.sln
dotnet run --project DesktopBoard.csproj
```

빌드 중 실행 파일 잠금 오류가 발생하면 현재 실행 중인 인스턴스를 종료하거나:
```powershell
Get-Process DesktopBoard -ErrorAction SilentlyContinue | Stop-Process -Force
```
후 다시 빌드하십시오.

## 코드 구조
| 파일 | 설명 |
|------|------|
| `MainWindow.xaml` | UI 레이아웃 및 리소스 (스타일, 컨트롤) |
| `MainWindow.xaml.cs` | 이벤트 핸들러 및 전체 로직 (도형/이미지/메모/페이지) |
| `App.xaml` | 전역 Application 리소스 |

## 향후 개선 아이디어
- 별 꼭짓점 개수 사용자 지정
- 선택된 도형 이동/변형 기능
- 이미지/도형 레이어 패널
- 페이지 전체 저장/불러오기 (JSON → RTF + StrokeCollection 직렬화) 고도화
- 다국어(한국어/영어) 지원

## 라이선스
명시된 라이선스가 없다면 개인 학습/개인 사용 용도로만 사용하세요. 필요 시 LICENSE 파일을 추가해 주세요.

---
기능 제안이나 문제는 Issue 로 남겨 주세요! 😊
