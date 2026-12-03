
#!/bin/bash
# VNM Coverage Dashboard for macOS/Linux
set -e
export PATH="$PATH:$HOME/.dotnet/tools"
cd "$(dirname "$0")"

# Backend coverage
echo "Generating backend coverage report..."
if [ -d "../BackEnd/Tests" ]; then
  while IFS= read -r project; do
    echo "Running tests: $project"
    dotnet test "$project" \
        --collect:"XPlat Code Coverage" \
        --results-directory "../BackEnd/Tests/TestResults" \
        || echo "Tests failed: $project"
done < <(find ../BackEnd/Tests -name "*.csproj")

  if [ -d "../BackEnd/Tests/TestResults" ]; then
    reportgenerator \
    "-reports:../BackEnd/Tests/TestResults/**/coverage.cobertura.xml" \
    "-targetdir:../TestCoverage/backend" \
    "-reporttypes:Html"
    echo "Backend coverage report generated at ../TestCoverage/backend/index.html"
  fi
else
  echo "Backend test directory not found."
fi

# UI coverage
echo "Generating UI coverage report..."
if [ -d "../ReactUI" ]; then
  cd ../ReactUI
  npm run test -- --coverage || echo "UI tests failed."
  if [ -d "coverage" ]; then
    mkdir -p ../TestCoverage/ui
    cp -r coverage/* ../TestCoverage/ui/
    echo "UI coverage report generated at ../TestCoverage/ui/index.html"
  fi
  cd -
else
  echo "UI directory not found."
fi

# Summary page
if [ -d "../TestCoverage" ]; then
  echo "<html><body><h1>Test Coverage Dashboard</h1><ul>" > ../TestCoverage/index.html
  [ -f ../TestCoverage/backend/index.html ] && echo "<li><a href='backend/index.html'>Backend Coverage</a></li>" >> ../TestCoverage/index.html
  [ -f ../TestCoverage/ui/index.html ] && echo "<li><a href='ui/index.html'>UI Coverage</a></li>" >> ../TestCoverage/index.html
  echo "</ul></body></html>" >> ../TestCoverage/index.html
  echo "Summary dashboard generated at ../TestCoverage/index.html"
else
  echo "TestCoverage directory not found."
fi
