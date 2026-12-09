# HJ 뷰어 PWA 배포 가이드

GitHub Pages로 PWA를 배포하면 Android와 iPhone 브라우저에서 앱처럼 설치할 수 있습니다.

## 1. GitHub Pages 활성화

1. GitHub 저장소의 **Settings**를 엽니다.
2. 왼쪽 **Pages** 메뉴를 엽니다.
3. **Build and deployment**의 **Source**를 `GitHub Actions`로 선택합니다.

## 2. 배포

`main` 브랜치에 이 변경 사항을 푸시하면 `.github/workflows/pages.yml`이 자동으로 PWA를 배포합니다.

## 3. 휴대폰 설치

배포 후 GitHub Pages 주소를 휴대폰 브라우저에서 엽니다.

### Android / Chrome

1. 브라우저 메뉴를 엽니다.
2. **앱 설치** 또는 **홈 화면에 추가**를 선택합니다.

### iPhone / Safari

1. 공유 버튼을 누릅니다.
2. **홈 화면에 추가**를 선택합니다.

## 이후 앱스토어 전환

PWA가 안정화되면 동일한 `wwwroot/index.html`을 Capacitor 또는 MAUI WebView에 연결해 스토어 패키지로 전환할 수 있습니다.
