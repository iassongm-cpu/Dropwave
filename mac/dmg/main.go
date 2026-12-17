// Convert a macOS app ZIP into a Finder drag-to-install disk image.
// Read the ZIP directly so Windows never translates symlinks or file modes.
package main

import (
	"archive/zip"
	"fmt"
	"io"
	"io/fs"
	"os"
	"path"
	"strings"

	"github.com/leaanthony/dmg/hfsplus"
	"github.com/leaanthony/dmg/udif"
)

func main() {
	if len(os.Args) != 3 {
		fmt.Fprintln(os.Stderr, "Usage: go run . input.zip output.dmg")
		os.Exit(2)
	}
	if err := build(os.Args[1], os.Args[2]); err != nil {
		fmt.Fprintln(os.Stderr, err)
		os.Exit(1)
	}
}

func build(input, output string) error {
	archive, err := zip.OpenReader(input)
	if err != nil {
		return err
	}
	defer archive.Close()

	// Some ZIP writers omit directory entries. Build the parents on demand.
	root := &hfsplus.Entry{Kind: hfsplus.KindDir}
	entries := map[string]*hfsplus.Entry{".": root}
	app := ""
	executable := false
	for _, f := range archive.File {
		name := strings.TrimSuffix(f.Name, "/")
		if !fs.ValidPath(name) || strings.ContainsAny(name, "\\:\x00") {
			return fmt.Errorf("invalid ZIP path %q", name)
		}
		top, _, _ := strings.Cut(name, "/")
		if !strings.HasSuffix(top, ".app") {
			continue
		}
		if app == "" {
			app = top
		} else if top != app {
			return fmt.Errorf("expected a single .app in %s", input)
		}
		parent := root
		key := "."
		for _, component := range strings.Split(name, "/") {
			key = path.Join(key, component)
			if parent.Kind != hfsplus.KindDir {
				return fmt.Errorf("invalid parent for %s", name)
			}
			if entries[key] == nil {
				entry := &hfsplus.Entry{Name: component, Kind: hfsplus.KindDir}
				entries[key] = entry
				parent.Children = append(parent.Children, entry)
			}
			parent = entries[key]
		}
		entry := parent
		mode := f.Mode()
		if entry.Kind != hfsplus.KindDir || (len(entry.Children) > 0 && !mode.IsDir()) {
			return fmt.Errorf("conflicting ZIP entries for %s", name)
		}
		entry.Mode = uint16(mode.Perm())
		if mode.IsDir() {
			continue
		}
		if !mode.IsRegular() && mode&fs.ModeSymlink == 0 {
			return fmt.Errorf("unsupported file mode for %s", name)
		}
		r, err := f.Open()
		if err != nil {
			return err
		}
		data, err := io.ReadAll(r)
		r.Close()
		if err != nil {
			return err
		}
		if mode&fs.ModeSymlink != 0 {
			target := string(data)
			if target == "" || path.IsAbs(target) || strings.ContainsAny(target, "\\:\x00") ||
				!strings.HasPrefix(path.Join(path.Dir(name), target), app+"/") {
				return fmt.Errorf("invalid symlink %s -> %q", name, target)
			}
			entry.Kind, entry.Target = hfsplus.KindSymlink, target
		} else {
			entry.Kind, entry.Data = hfsplus.KindFile, data
			if path.Dir(name) == app+"/Contents/MacOS" && mode.Perm()&0111 != 0 {
				executable = true
			}
		}
	}
	if !executable || entries[app+"/Contents/Info.plist"] == nil {
		return fmt.Errorf("ZIP must contain an app with Info.plist and a Unix executable in Contents/MacOS")
	}
	volume := &hfsplus.Volume{
		Name:      strings.TrimSuffix(app, ".app"),
		CreatedAt: archive.File[0].Modified,
		Children:  append(root.Children, &hfsplus.Entry{Name: "Applications", Kind: hfsplus.KindSymlink, Target: "/Applications", Mode: 0777}),
	}
	raw, err := hfsplus.Build(volume)
	if err != nil {
		return err
	}
	file, err := os.OpenFile(output, os.O_WRONLY|os.O_CREATE|os.O_EXCL, 0644)
	if err != nil {
		return err
	}
	if err := udif.Build(file, raw, "whole disk (Apple_HFS : 0)"); err != nil {
		file.Close()
		os.Remove(output)
		return err
	}
	return file.Close()
}
