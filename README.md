# HJ 뷰어 (HJViewer)

3MB~50MB 이상의 대용량 한국어 텍스트 소설(`.txt`)과 EPUB(`.epub`)을 0.1초 이내에 열어볼 수 있는 **가상 페이지네이션 & 증분 가상 스크롤** 기반 뷰어입니다. Windows 데스크톱 앱과 Android/iPhone용 PWA를 제공합니다.

## 다운로드 및 실행 (사용자용)
1. 우측 **[Releases]** 메뉴에서 최신 버전의 `HJViewer-vX.X.X-win-x64.exe`를 내려받아 바로 실행합니다.
2. ZIP 패키지가 필요하면 `HJViewer-vX.X.X-win-x64.zip`도 사용할 수 있습니다. (.NET 별도 설치 불필요)
3. `.txt` 또는 `.epub` 파일을 우클릭해 **[연결 프로그램] → `HJViewer.exe`**로 등록하면 더블클릭만으로 바로 열립니다.

또는 앱의 **파일 열기** 버튼이나 창으로 TXT/EPUB 파일을 끌어다 놓아 열 수 있습니다.

새 Windows 버전이 릴리즈되면 앱 시작 시 업데이트 여부를 확인하고, 승인 후 단일 EXE를 자동으로 교체합니다.

## 모바일 PWA 설치

GitHub Pages 배포가 완료되면 휴대폰 브라우저에서 PWA 주소를 엽니다.

- Android Chrome: 브라우저 메뉴에서 **앱 설치** 또는 **홈 화면에 추가** 선택
- iPhone Safari: 공유 버튼에서 **홈 화면에 추가** 선택

PWA 배포 방법과 상세 설정은 `PWA_SETUP.md`를 참고하세요.

PWA 앱을 다시 열면 마지막으로 본 TXT 또는 EPUB 본문과 읽기 위치를 자동으로 복원합니다.

## AI 문단 정리

파일을 열고 상단의 **문단 정리**를 선택한 뒤 [Google AI Studio](https://aistudio.google.com/apikey)에서 발급한 Gemini API 키를 입력합니다. 전송 안내를 확인하고 시작하면 줄바꿈 주변 본문이 Google에 전송됩니다. 무료 이용 시 전송 내용이 Google 제품 개선에 사용될 수 있으므로 민감한 내용이나 전송 권한이 없는 파일은 사용하지 마세요. API 키는 저장하지 않습니다.

Gemini의 무료 이용 한도는 제한되어 있으며, 대용량 파일은 여러 요청이 필요합니다. 유료 결제를 설정한 계정에는 요금이 발생할 수 있으니 [요금 및 한도](https://ai.google.dev/gemini-api/docs/pricing)를 확인하세요. 인터넷 연결이 필요합니다. 정리 중 취소하거나 오류가 나면 결과는 적용되지 않습니다.

추천 기본값은 로컬 규칙 정리입니다. 인터넷이나 API 키 없이 장편 소설의 잘린 줄바꿈을 정리하며 원본 파일은 덮어쓰지 않고 별도 TXT로 저장할 수 있습니다. Gemini 방식은 선택 기능이며 무료 한도와 외부 전송 제한이 적용됩니다.

AI가 삭제할 줄바꿈 위치만 제안하며, 나머지 글자와 띄어쓰기는 그대로 보존합니다. 판단이 틀릴 수 있으므로 결과를 확인하세요. 원본 파일은 덮어쓰지 않으며 결과를 별도 UTF-8 TXT로 저장하거나 뷰어에서 열 수 있습니다. EPUB은 뷰어에서 추출한 본문만 TXT로 저장하며 원래 EPUB 서식은 포함하지 않습니다.

## 새 버전 자동 빌드 및 배포 방법
코드를 수정한 뒤 버전 태그(`v*`)를 푸시하면 GitHub Actions가 자동으로 self-contained `.exe` 패키지를 빌드해 Releases에 업로드합니다.

```bash
git add .
git commit -m "Update viewer"
git push origin main

git tag v1.0.0
git push origin v1.0.0
```
